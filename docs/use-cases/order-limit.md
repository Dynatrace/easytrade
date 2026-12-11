# Order Limit

| | |
|---|---|
| Flag key | `quick_buy_order_limit` |
| Type | Number: the largest order value allowed, in dollars |
| Default | No limit |
| Targeting key | Account ID |
| Read by | `broker-service` |
| Blast radius | Quick buy only (`POST /broker-service/v1/trade/buy`) |

Order Limit shows how a wrong value in a feature flag can hurt the business while every
technical signal stays green, and how Feature Management lets you fix it without a
redeploy.

## What the user sees

Quick buy is the **Buy** form on an instrument's page. With no limit, or an order below the
limit, it works as it always has. When the order value (quantity × price) is above the
limit, the broker rejects it and the page shows an error toast with the reason, for
example:

> Order value 4200.00 exceeds the order limit of 100.00

No trade is created, no money moves, and no shares change hands. Quick sell and long buy
are not limited.

## The story

| Step | Flag value | What happens |
|---|---|---|
| 1. Before | Not set | Quick buys go through. This is the baseline. |
| 2. Risk sets a limit | `100000` | A $100,000 cap per order. No order is big enough to hit it, and nothing changes. |
| 3. The typo | `100` | Someone enters `100` instead of `100000`. Most quick buys are now rejected. The rejections are HTTP 400s, client errors rather than server failures, so the technical view of `broker-service` stays quiet. The drop in successful trades and the value lost show in the business events. |
| 4. The fix | `100000` | Quick buys go through again, with no redeploy. |

Because the account ID is the targeting key, you can also set a different limit for some
accounts than for others.

## How the limit works

The broker evaluates the flag on every quick buy, with the account ID as the targeting
key, after it has the price and before it writes anything:

```
order value = quantity × open price         (the transaction fee is not included)

order value > limit   →  rejected with HTTP 400
otherwise             →  the buy continues as before
```

- An order worth exactly the limit goes through.
- The limit is checked before the balance. An order above the limit is always an
  order-limit rejection, even if the account couldn't have paid for it.
- A negative limit counts as `0`. A value that isn't a number counts as no limit.
- Without Feature Management (no `DT_FM_SDK_KEY`), or while the flag doesn't exist, there
  is no limit. The flag has no environment variable.

### The rejection

```json
{
  "statusCode": 400,
  "message": "Order value 4200.00 exceeds the order limit of 100.00",
  "orderValue": 4200.00,
  "orderLimit": 100.00
}
```

`orderValue` and `orderLimit` are only on this rejection. Other 400s from the quick buy,
such as not enough money, have just `statusCode` and `message`. Because a rejected order
has no `entryPrice`, `orderValue` is how a business event can tell how much a rejection
cost.

## Flow

```mermaid
flowchart TD
    form[Buy form on the instrument page] --> ep["POST /v1/trade/buy"]
    ep --> ctx["Read balance, instrument, price, product"]
    ctx --> flag["quick_buy_order_limit<br/>(targeting key: account ID)"]
    flag --> chk{"quantity × price<br/>> limit?"}
    chk -->|yes| rej["400: order limit exceeded<br/>(nothing is written)"]
    chk -->|no| money{"Enough money?"}
    money -->|no| nomoney["400: not enough money"]
    money -->|yes| write["Create the trade,<br/>update balance and holdings"]
```

## What the load generator does

The `deposit_and_buy_success` visit deposits between $500 and $1,500 (`DEPOSIT_MIN_VALUE`,
`DEPOSIT_MAX_VALUE`), then quick-buys a random quantity worth between one unit and the
deposit. A rejection doesn't break the visit: it only clicks **Buy**. The other buy visit,
`deposit_and_long_buy_error`, is a long buy and is never limited.

Estimated share of those quick buys that a limit rejects (from the deposit range and
random quantities, not measured):

| Limit | About |
|---|---|
| `100` | 95 % or more |
| `250` | 75 % |
| `500` | 45 % |
| `750` | 20 % |
| `1000` | 10 % |
| `1500` and above | 0 % |

`deposit_and_buy_success` is only one of the load generator's visits, so the volume is modest.
To get more quick buys, raise `DEPOSIT_AND_BUY_SUCCESS_WEIGHT`.

## Running it next to the problem patterns

The limit lives in the broker's quick-buy code, not in the problem-pattern middleware, and
it has its own flag, so it doesn't change any pattern. Some patterns change what you see
while it is on:

| Pattern | Effect together with a limit |
|---|---|
| [DbNotResponding](../problem-patterns/db-not-responding.md) | Don't run both. The limit is checked before the trade is written, so a rejected order never reaches the database: only orders within the limit fail with the database error, and the failure rate looks lower than the pattern alone. |
| [HighCpuUsage](../problem-patterns/high-cpu-usage.md) | Rejections are slowed down like every other request, but the story doesn't change. Avoid running it at the same time anyway, so response times stay readable. |
| [CreditCardValidation](../problem-patterns/credit-card-validation.md) | It only covers deposits and withdrawals, but rejected deposits leave balances low, so quick buys also fail with "Not enough money". Those 400s have no `orderValue` or `orderLimit`, so they stay apart from limit rejections. |
| The other patterns | They run in other services and don't interact. |

`trading_signals` is independent and can run at the same time.

## Tuning and safety

Set the flag on an environment that a single deployment uses: every deployment that shares
the SDK key gets the change. A limit of `0` or lower rejects every quick buy.

## Source

- `broker-service`: `TradeService.EnforceOrderLimit`, `OrderLimitExceededException`, and
  `OrderLimitErrorResponse`.
- `frontend`: `quickBuy` in `src/api/transaction`, which shows the broker's message for a 400.
