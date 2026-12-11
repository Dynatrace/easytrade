# EasyTradeBrokerService

This service manages account balances and processes trades. It leverages gRPC to communicate with the `db-adapter` service for data persistence.

## Technologies used

- .NET 10 (ASP.NET Core)
- Docker
- gRPC

## Local build instructions

### Standard .NET Development

```bash
dotnet build
dotnet test test/BrokerService.test.csproj
dotnet run --project src/BrokerService.csproj
```
### Docker Build

From the repository root:

```bash
make build services=broker-service      # build the image from local source
make redeploy services=broker-service   # rebuild and recreate it in the running stack
```

`make` handles the build context and the shared `src/proto/` definitions for you. Run
`make help` for every target.

## Endpoints

See [`broker-service.http`](broker-service.http) for the full request collection - run it
straight from your editor. Plus `/version`, `/livez` and `/readyz`.

## Problem patterns

### Db not responding

When enabled, no new records will be added to Trade table, as they will fail.

### High CPU usage

When enabled every request will be delayed by **HIGH_CPU_USAGE_REQUEST_DELAY_MS** or default value if env var not set. During this time Collatz conjecture will be calculated for random numbers on to add a significant load to cpu. It will be run on **HIGH_CPU_USAGE_CONCURRENCY** tasks.

### Credit card validation

When enabled, the `cardNumber` field from deposit and withdraw request bodies is validated against the mainframe before the operation is processed. If the mainframe deems the card invalid, the request is rejected with a `400` response.

If the mainframe is unreachable, returns an error, or `MAINFRAME_SERVICE_ADDRESS` is not configured, the middleware fails open and the request proceeds normally. This means `MAINFRAME_SERVICE_ADDRESS` is only required when the flag is enabled.

The problem patterns are toggled in Dynatrace Feature Management. The service reads its SDK key from **DT_FM_SDK_KEY**. When it is unset, the flags are set once at startup from **ENABLE_DB_NOT_RESPONDING**, **ENABLE_HIGH_CPU_USAGE** and **ENABLE_CREDIT_CARD_VALIDATION** (all `false` by default). **DT_FM_CONFIG_ORIGIN** and **DT_FM_METRICS_ORIGIN** optionally override where the provider connects. See [Feature Management setup](../../docs/feature-management/index.md).

| Environment variable | Description |
| -------------------- | ----------- |
| `MAINFRAME_SERVICE_ADDRESS` | Base URL of the mainframe service (e.g. `https://<mainframe-host>:<port>`). Only required when the flag is enabled. |

## Trading Signals

`GET /v1/instrument/signals?accountId=` returns a Buy/Hold/Sell signal and hit rate per
instrument for the Instruments page. The `trading_signals` string flag selects the
release: `off` (empty list), `v1` (slow: one price request per instrument and a quadratic
calculation) or `v2` (one batched request, single pass). The account ID is the flag's
targeting key. The flag has no environment variable: without Feature Management it is
`off`. **TRADING_SIGNALS_REPLAY_HOURS** (default 12, 1 to 24) sets how many hours of
prices each signal replays, and so how slow `v1` is. See
[Trading Signals](../../docs/use-cases/trading-signals.md).

## Order Limit

`POST /v1/trade/buy` (quick buy) rejects an order worth more than the `quick_buy_order_limit`
number flag with `400`. The order value is quantity × open price, and the check runs before
anything is written. The body is the usual `{statusCode, message}` plus `orderValue` and
`orderLimit`. The account ID is the flag's targeting key. The flag has no environment
variable: without Feature Management there is no limit. Quick sell and long buy are not
limited. See [Order Limit](../../docs/use-cases/order-limit.md).

## Flag change events

`GET /v1/feature-flags/events` is a server-sent event stream: each Feature Management
change sends a `flags-changed` event with `{"flags":[...]}` (the changed flag keys, or an
empty list when the provider doesn't say). The Instruments page uses it to reload its
signals. Each connection ends after 5 minutes or when the service shuts down (the browser
reconnects), with a heartbeat every 15 seconds. Every connection starts with a
`flags-connected` event, and every event's ID is the configuration version; when the
browser reconnects with an older `Last-Event-ID`, the new connection starts with a
`flags-changed` event with an empty list, so changes in between aren't lost. Without
Feature Management the endpoint sends a single `flags-unsupported` event and ends. The
problem-pattern middleware skips this endpoint.
