# Problem patterns — how they work

> **Audience:** Anyone enabling or investigating an injected fault in EasyTrade.

A *problem pattern* is a deliberate, reversible fault that EasyTrade can inject into
itself. Each one surfaces as a recognisable problem — a failure-rate spike, a slowdown,
a blocked business process, CPU throttling — without anyone having to touch the
deployment.

## The mechanism

Every pattern follows the same three-step shape.

```mermaid
flowchart LR
    op["Operator<br/>(Feature Management app)"] -->|toggle flag| fm[Dynatrace Feature Management]
    fm -->|flag configuration| svc["Affected service<br/>evaluates the flag in-process"]
    svc --> eff["Injects the fault on the<br/>next request or tick"]
```

1. **Dynatrace Feature Management** holds every flag. It is the single source of truth;
   see [Feature Management setup](../feature-management/index.md) for the flags to
   create.
2. **The affected service evaluates the flag itself** through the Dynatrace
   [OpenFeature](https://openfeature.dev/) provider for its language. The provider keeps
   a copy of the flag configuration in sync in the background, so evaluating a flag
   makes no network call.
3. **The fault is injected inline** — in middleware, in a repository override, in a
   background tick, or in a Kubernetes reconcile loop.

Because the flag is read per request or per tick, a change in Feature Management takes
effect within about 10 seconds. The *symptom* may take longer to clear: see
[ErgoAggregatorSlowdown](ergo-aggregator-slowdown.md), where one flip costs up to 15
minutes of reduced traffic.

## Where each pattern lives

| Flag ID | Injected by | Injection point | Visible as |
|---|---|---|---|
| `db_not_responding` | `broker-service` → `db-adapter` → database | `TradeRepositoryWithDbNotResponding` | Trade creation fails with a driver-level error |
| `ergo_aggregator_slowdown` | `offerservice` | `slowdownMiddleware` | Slow offer responses, then a 15-minute traffic drop |
| `factory_crisis` | `background-service` | `thirdparty` runner tick | Credit-card orders stuck in `CARD_ERROR` |
| `high_cpu_usage` | `broker-service` (+ `background-service` operator on K8s) | `HighCpuUsageMiddleware` | Response-time spike, high CPU, CPU throttling on K8s |
| `credit_card_meltdown` | `credit-card-order-service` | `OrderController.getLatestStatus` | `ArithmeticException` on the Credit Card tab |
| `credit_card_memory_leak` | `credit-card-order-service` | `OrderSnapshotCache` background tick | Steady heap growth and GC pressure, then `OutOfMemoryError` and pod restarts |
| `credit_card_validation` | `broker-service` | `CreditCardValidationMiddleware` | Deposits/withdrawals rejected with HTTP 400 |

## Turning a pattern on and off

Toggle the flag in the Dynatrace Feature Management app. The services pick up the change
within about 10 seconds; nothing needs a restart.

Without a Feature Management SDK key (`DT_FM_SDK_KEY`), set the pattern's `ENABLE_*`
environment variable (Helm: `global.featureFlags.*`) at deploy time instead, for example
`ENABLE_HIGH_CPU_USAGE=true make start`. The value is read once at startup, so turning
the pattern off again means redeploying. See
[Without Feature Management](../feature-management/index.md#without-feature-management).

## Flag defaults and lockdown

Every flag defaults to off in code. A flag that is missing from Feature Management, or an
`ENABLE_*` variable that is unset, keeps its pattern off.

Who may change a flag is controlled in Dynatrace, by who has access to Feature
Management. To hand out an environment that cannot be broken by its users, don't give
them access to change its flags, or deploy it without an SDK key: flags then change only
through a redeploy.

## Effect by pattern

| Effect | Pattern |
|---|---|
| Failure rate on trade creation, originating in the database tier | [DbNotResponding](db-not-responding.md) |
| Service slowdown followed by reduced upstream traffic | [ErgoAggregatorSlowdown](ergo-aggregator-slowdown.md) |
| Stalled business process, no technical errors | [FactoryCrisis](factory-crisis.md) |
| Resource saturation and, on Kubernetes, CPU throttling | [HighCpuUsage](high-cpu-usage.md) |
| Unhandled exception reaching the end user | [CreditCardMeltdown](credit-card-meltdown.md) |
| Memory leak ending in out-of-memory restarts | [CreditCardMemoryLeak](credit-card-memory-leak.md) |
| Deposits and withdrawals rejected by an external dependency | [CreditCardValidation](credit-card-validation.md) |
