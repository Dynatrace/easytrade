# Trading Signals

| | |
|---|---|
| Flag key | `trading_signals` |
| Type | String: `off`, `v1`, `v2` |
| Default | `off` |
| Targeting key | Account ID |
| Read by | `broker-service` |
| Blast radius | The **Instruments** page and the endpoint it waits for, `GET /broker-service/v1/instrument/signals` |

Trading Signals shows how a feature release can hurt performance, and how Feature
Management lets you roll it back and ship a fix without a redeploy.

## What the user sees

With the flag on, every card on the **Instruments** page gets a **Buy**, **Hold**, or
**Sell** badge. Hover over a badge to see its hit rate, for example 47 %: how often the
strategy's recent Buy and Sell calls were right. With the flag `off`, there are no
badges.

The Instruments page waits for the signals before it shows the cards, so the variant
decides how fast the whole page loads:

- `off`: the broker answers immediately, and the page loads as it always has.
- `v1`: the page shows a spinner for about 1.5 seconds longer.
- `v2`: the page loads immediately, with the same badges as `v1`.

The page asks for the signals on every visit, without caching, so each visit shows the
current variant's cost. If the signals request fails, the page shows the cards without
badges. Other pages don't call the signals endpoint.

You don't need to refresh the page after changing the flag. While the Instruments page is
open, it listens to `broker-service` for flag changes and reloads the signals a few
seconds after you change the flag in Feature Management, with a spinner for as long as the
new variant takes. See [Live reload](#live-reload).

## The story

| Step | Flag value | What happens |
|---|---|---|
| 1. Before the release | `off` | The Instruments page loads immediately, without badges. This is the baseline. |
| 2. Release v1 | `v1` | Badges appear, but the Instruments page takes about 1.5 seconds longer to load. In Dynatrace, the signals endpoint's response time jumps from under a millisecond to about 1.5 seconds. |
| 3. Roll back | `off` | The page is fast again, with no redeploy. |
| 4. Release the fix | `v2` | Badges are back, and the page loads immediately. |

Because the account ID is the targeting key, you can also serve `v1` to some accounts
and `v2` to others at the same time and compare the two in Dynatrace.

## Why v1 is slow

To score its hit rate, the strategy replays the last 12 hours of prices (720 one-minute
prices per instrument) and works out a signal for every minute.

**In plain terms:** picture reading a book and summing up the story at the end of every
page. `v1` starts again from page 1 every time. `v2` keeps a bookmark. Both get the same
answer, but `v1` reads about 260,000 pages instead of 720.

**Another way to see it:** think of a running total. When a new number arrives, `v1`
adds up the whole column again from the top. `v2` keeps the total so far and folds the
new number into it. The answer is the same, but the column keeps getting longer, so
`v1`'s work grows with the square of its length.

| | `v1` | `v2` |
|---|---|---|
| Moving average | Rebuilt from the first price, for every minute | Carried forward, folding in each minute once |
| Work per average, 12 hour window | About 260,000 updates | 720 updates |
| Price fetching | One request per instrument, one after another (15 in total) | One request for all instruments, reused for a minute |
| Time per request | About 1.5 seconds | A few milliseconds |
| Result | Signals and hit rates from the latest prices | The same signals and hit rates, from prices up to a minute old |

**For developers:** the signal compares a fast and a slow exponential moving average
(EMA). An EMA depends on every earlier price, and `v1` recomputes it from the first price
for each minute, so its work grows with the square of the number of prices. With a few
test prices the waste is invisible; with a full window it costs seconds of CPU. `v2`
carries both averages forward in a single pass. `v1` also fetches each instrument's
prices one at a time, where `v2` makes one request for all instruments and reuses price
data the portfolio chart already loads. That reuse means `v2`'s prices can be up to a
minute older than `v1`'s, so just after a new price arrives the two can briefly show a
different badge or hit rate. The calculation itself gives the same result.

In Dynatrace, a slow `v1` request shows its time spent in `broker-service`, in the
`TradingSignal.EmaFromFirstPrice` method, after a run of calls to `pricing-service`.

Unlike [HighCpuUsage](../problem-patterns/high-cpu-usage.md), which slows down every
`broker-service` request, `v1` slows down only this endpoint. Don't run the two at the
same time: `HighCpuUsage` lowers the broker's CPU limit, which makes `v1` even slower,
and the two become hard to tell apart.

## Flow

```mermaid
flowchart TD
    page[Instruments page] --> ep["GET /v1/instrument/signals?accountId="]
    ep --> flag{trading_signals}
    flag -->|off| empty[Empty list]
    flag -->|v1| loop["For each instrument, one at a time:<br/>GET pricing-service /v1/prices/instrument/{id}?records=720<br/>then recompute every EMA from the first price"]
    flag -->|v2| batch["One request for all instruments (cached for a minute):<br/>GET pricing-service /v1/prices/instruments?since=…<br/>then one pass per instrument"]
    loop --> sig[Signal + hit rate per instrument]
    batch --> sig
```

## How the signal works

The strategy is a moving-average crossover, a classic trend-following signal. It has
three parts.

### 1. The moving averages

An exponential moving average (EMA) is a smoothed price: it reacts to each new price but
remembers the past. Every minute, the average is updated like this:

```
new EMA = α × latest price + (1 − α) × previous EMA        where α = 2 / (period + 1)
```

- The **fast EMA** uses a period of 12 minutes (α ≈ 0.15) and follows the price closely.
- The **slow EMA** uses a period of 26 minutes (α ≈ 0.07) and changes slowly.
- Both start at the first price in the replayed window.

Each value is built from the one before it. `v2` relies on that and carries the previous
value forward; `v1` rebuilds it from the first price every time.

### 2. The signal

For each minute, the two averages are compared:

```
gap = (fast EMA − slow EMA) / slow EMA

gap > +0.2 %   →  Buy     the price is accelerating upward
gap < −0.2 %   →  Sell    the price is accelerating downward
otherwise      →  Hold
```

The 0.2 % band keeps the signal from flipping on tiny moves. With EasyTrade's generated
prices, that works out to roughly 27 % Buy, 47 % Hold, and 26 % Sell. The badge on an
instrument card is the signal at the latest minute.

### 3. The hit rate

To judge how good the strategy is, it replays the whole window:

1. It works out the signal for every minute. Hold counts as no call.
2. It starts at minute 26, once the slow EMA has warmed up, and stops 15 minutes before
   the end, so that every call has a known outcome.
3. A call is a **hit** if the price 15 minutes later moved the way the call said: higher
   for Buy, lower for Sell.
4. Hit rate = hits ÷ calls, rounded to two decimals. With no Buy or Sell calls there is
   no hit rate.

A hit rate of 47 % means that recent Buy and Sell calls were right 47 % of the time. With
EasyTrade's random prices, expect roughly 40 % to 55 %, about a coin flip. The badge
shows it in its tooltip.

### Edge cases

Instruments with fewer than 26 prices get no signal. Any flag value other than `v1` or
`v2` counts as `off`, and the service logs a warning. Without Feature Management (no
`DT_FM_SDK_KEY`), the flag is always `off`.

## Detecting it in Dynatrace

Dynatrace's built-in response-time detection judges `broker-service` as a whole. The
signals endpoint is only a small share of the broker's requests, so in our tests `v1` did
not raise a problem on its own. To get a problem, add a custom anomaly detector in the
**Anomaly Detection** app with a static threshold on the endpoint's median response time:

```
timeseries p50 = percentile(dt.service.request.response_time, 50),
  filter: { k8s.namespace.name == "easytrade" and dt.service.name == "BrokerService"
            and endpoint.name == "/v1/instrument/signals" },
  interval: 1m
```

Alert when the value is above `1000000` (microseconds, so 1 second) in 3 of 5 samples.
With these settings, a problem opened about 5 minutes after `v1` was turned on and closed
about 6 minutes after the rollback to `off`.

## Live reload

`broker-service` relays Feature Management changes to the browser as server-sent events at
`GET /broker-service/v1/feature-flags/events`. The Dynatrace provider tells the broker
when the flag configuration changes; the broker sends a `flags-changed` event with the
changed flag keys, and the Instruments page reloads its signals when the list includes
`trading_signals`, showing the spinner while the new variant loads. When the list is empty
(the provider didn't say which flags changed) it refreshes them in the background instead
and keeps showing the current ones. In our tests the event arrived about 5 seconds after
the change, and the broker was already serving the new variant by then.

- The current provider lists every flag on each change, so changing any flag, a problem
  pattern for example, also reloads the signals once.
- Each connection ends after 5 minutes and the browser reconnects. A heartbeat every 15
  seconds keeps proxies from closing it. A connection also ends when the broker starts
  shutting down, so open Instruments pages don't delay a rollout (Kestrel would otherwise
  wait up to 30 seconds for them).
- No change is lost between two connections: each event carries the configuration version
  as its ID, and when the browser reconnects with an older one the broker starts the new
  connection with a `flags-changed` event with an empty list. If the browser gives up on the
  stream (it does after an error answer, such as a 502 while the broker restarts), the page
  opens a new one, waiting 1 second and doubling up to 30, and refreshes the signals once
  it's open.
- The problem-pattern middleware (`HighCpuUsage`, `CreditCardValidation`) skips this
  endpoint, so `HighCpuUsage` doesn't burn CPU on every connection.
- Without Feature Management (no `DT_FM_SDK_KEY`) flags can't change at runtime: the
  endpoint sends a single `flags-unsupported` event, the page closes the stream, and it
  behaves as before.

Every connection is a long request in Dynatrace. In our tests the stream's requests were
counted in `broker-service`'s service metrics and pushed the service's p90 response time
from about 70 ms to about 1.3 s, while the p50 stayed at about 12 ms. To keep them out,
stop OneAgent from tracing them. The `tracing` Monaco project creates the rule
(`monaco deploy manifest.yaml -e dev -p tracing`, see [monaco/README.md](../../monaco/README.md)).
To create it by hand instead, go to **Settings > Collect and capture > Distributed tracing >
Trace sampling for HTTP requests** and add a rule for the path `/v1/feature-flags/events`
(equals, any HTTP method) with **Disable tracing for matching HTTP requests** turned on,
scoped to the `broker-service` process group. The Monaco rule applies to the whole
environment, because a process group ID differs per tenant; no other service serves that
path. In our tests, about 5 minutes after the rule was created the stream's spans and its entry in `dt.service.request.count` were gone and the
service's p90 was back to about 50–70 ms, while the other `broker-service` requests were
still traced. The stream itself keeps working; only its tracing is off. Endpoint detection
rules ("Suppress request") did not work for it: OneAgent names these endpoints itself.

## Tuning and safety

`v1` uses the broker's CPU while it computes. Measured on Kubernetes with the Helm
chart's defaults (600m CPU limit for `broker-service`, default load generator calling the
endpoint about 14 times a minute): `v1` requests take about 1.5 seconds, the broker uses
about a third of its CPU limit, and other `broker-service` endpoints keep their usual
response times. More traffic on the Instruments page means more CPU.

Turn `v1` on while the broker is running and warmed up, as in a live demo. If
`broker-service` starts with `v1` already on under load, the not-yet-optimized code can
saturate the CPU limit: the Instruments page then takes tens of seconds to load and
every `broker-service` endpoint slows down. Turn the flag off, or lower the window, and it
recovers.

| Variable | Default | Effect |
|---|---|---|
| `TRADING_SIGNALS_REPLAY_HOURS` | `12` | Hours of prices to replay, from 1 to 24. `v1`'s cost grows with the square: on a 600m limit, 8 hours take about 0.7 s, 12 hours 1.7 s, 16 hours 3 s, 24 hours 7 s. Lower it if `v1` slows down other endpoints. |

Turn `v1` on only in a Feature Management environment (SDK key) that a single
deployment uses: every deployment that shares the key gets the change.

## Source

- `src/broker-service/src/Entities/Signals/` — endpoint, service, and signal calculation
- `src/frontend/src/components/instrument/SignalBadge.tsx` — the badge
- `src/frontend/src/pages/protected/Instruments.tsx` — loads the signals
- `src/broker-service/src/Entities/FeatureFlags/` — the flag-change event stream
- `src/frontend/src/hooks/useFlagChanges.ts` — listens to it
