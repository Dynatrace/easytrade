# Feature Management setup

> **Audience:** Anyone deploying EasyTrade who wants to turn problem patterns and use-case
> features on and off.

EasyTrade's feature flags live in **Dynatrace Feature Management**. Each service that
reads a flag uses the [Dynatrace OpenFeature provider](https://github.com/orgs/Dynatrace/repositories?q=openfeature)
for its language. The provider fetches the flag configuration for one SDK key and
evaluates flags inside the service, so turning a flag on or off needs no restart or
redeploy.

Without an SDK key, EasyTrade still runs normally, and you can still turn problem
patterns on at deploy time with environment variables. See
[Without Feature Management](#without-feature-management).

## 1. Create the flags

Create these flags in the Feature Management app. The flag keys must match exactly:
the services look flags up by key.

| Flag key | Type | Default | Read by | What it does when on |
|---|---|---|---|---|
| `db_not_responding` | Boolean | off | broker-service | Trade creation fails with a database error. See [DbNotResponding](../problem-patterns/db-not-responding.md). |
| `ergo_aggregator_slowdown` | Boolean | off | offer-service | Offer responses slow down for 2 of the 5 simulated aggregator platforms, which then pause their queries. See [ErgoAggregatorSlowdown](../problem-patterns/ergo-aggregator-slowdown.md). |
| `factory_crisis` | Boolean | off | background-service | The card factory stops producing cards, so credit-card orders stall. See [FactoryCrisis](../problem-patterns/factory-crisis.md). |
| `credit_card_meltdown` | Boolean | off | credit-card-order-service | Checking the latest order status throws a division-by-zero error. See [CreditCardMeltdown](../problem-patterns/credit-card-meltdown.md). |
| `credit_card_memory_leak` | Boolean | off | credit-card-order-service | The service leaks heap until the JVM runs out of memory and restarts. See [CreditCardMemoryLeak](../problem-patterns/credit-card-memory-leak.md). |
| `high_cpu_usage` | Boolean | off | broker-service, background-service | Slows broker-service and burns CPU. On Kubernetes, background-service also lowers broker-service's CPU limit. See [HighCpuUsage](../problem-patterns/high-cpu-usage.md). |
| `credit_card_validation` | Boolean | off | broker-service | Deposits and withdrawals are validated against the mainframe service first. See [CreditCardValidation](../problem-patterns/credit-card-validation.md). |

The [use cases](../use-cases/index.md) add these flags:

| Flag key | Type | Variants | Default | Read by | What it does |
|---|---|---|---|---|---|
| `trading_signals` | String | `off`, `v1`, `v2` | `off` | broker-service | Buy/Hold/Sell badges on the Instruments page (hit rate in the tooltip). `v1` is a slow release, `v2` the fixed one. The account ID is the targeting key. See [Trading Signals](../use-cases/trading-signals.md). |
| `quick_buy_order_limit` | Number | any dollar amount | no limit | broker-service | Quick buys worth more than the value are rejected with a 400. The account ID is the targeting key. See [Order Limit](../use-cases/order-limit.md). |

A flag that is missing from Feature Management behaves like a flag that is off.

## 2. Create an SDK key

Create a server-side SDK key in Feature Management for the environment that holds these
flags. Every EasyTrade service uses the same key.

## 3. Give the key to EasyTrade

The services read the key from the `DT_FM_SDK_KEY` environment variable. Treat it as a
secret: keep it out of version control.

**Kubernetes (Helm).** Put the key in a Secret and point the chart at it:

```bash
kubectl -n easytrade create secret generic easytrade-feature-management \
  --from-literal=sdkKey='<your SDK key>'
helm upgrade --install easytrade helm/easytrade -n easytrade \
  --set global.featureManagement.existingSecret.name=easytrade-feature-management
```

Alternatively, `--set global.featureManagement.sdkKey=<your SDK key>` stores it in a
chart-managed Secret.

The services read the key at startup, so after adding or changing it, restart them:

```bash
kubectl -n easytrade rollout restart deployment \
  easytrade-broker-service easytrade-background-service \
  easytrade-credit-card-order-service easytrade-offer-service
```

**Docker Compose.** Export the variable in your shell before starting the stack. The
root `.env` file is tracked, so don't put the key there:

```bash
export DT_FM_SDK_KEY='<your SDK key>'
make start
```

Two optional variables override where the provider connects, for example to go through
a proxy:

| Variable | Default | Purpose |
|---|---|---|
| `DT_FM_CONFIG_ORIGIN` | Dynatrace CDN | Where flag configuration is fetched from |
| `DT_FM_METRICS_ORIGIN` | Dynatrace | Where flag evaluation metrics are sent |

## How quickly changes apply

Services pick up a changed flag within about 10 seconds. If a service can't reach
Feature Management when it starts, every flag uses its code default (off) until it
connects.

## Without Feature Management

When `DT_FM_SDK_KEY` is not set, each flag-reading service takes its flag values from
`ENABLE_*` environment variables instead. It reads them once at startup, so changing a
value means redeploying. Every variable defaults to `false`. Only `true` and `false`
(case-insensitive) are accepted: anything else is logged and treated as `false`.

| Flag key | Environment variable | Helm value |
|---|---|---|
| `db_not_responding` | `ENABLE_DB_NOT_RESPONDING` | `global.featureFlags.dbNotResponding` |
| `ergo_aggregator_slowdown` | `ENABLE_ERGO_AGGREGATOR_SLOWDOWN` | `global.featureFlags.ergoAggregatorSlowdown` |
| `factory_crisis` | `ENABLE_FACTORY_CRISIS` | `global.featureFlags.factoryCrisis` |
| `high_cpu_usage` | `ENABLE_HIGH_CPU_USAGE` | `global.featureFlags.highCpuUsage` |
| `credit_card_meltdown` | `ENABLE_CREDIT_CARD_MELTDOWN` | `global.featureFlags.creditCardMeltdown` |
| `credit_card_memory_leak` | `ENABLE_CREDIT_CARD_MEMORY_LEAK` | `global.featureFlags.creditCardMemoryLeak` |
| `credit_card_validation` | `ENABLE_CREDIT_CARD_VALIDATION` | `global.featureFlags.creditCardValidation` |

Every flag-reading service reads all seven variables, and the compose files and Helm
chart pass all of them to all four services. Set a flag once and every service that
uses it sees the same value.

The use-case flags have no environment variable: without Feature Management they stay
off.

**Kubernetes (Helm):**

```bash
helm upgrade --install easytrade helm/easytrade -n easytrade \
  --set global.featureFlags.highCpuUsage=true
```

**Docker Compose:**

```bash
ENABLE_HIGH_CPU_USAGE=true make start
```

When an SDK key is set, Feature Management is the only source: `ENABLE_*` values are
ignored, and each service logs a warning if any of them is `true`. An invalid SDK key
also counts as set. The service logs an error and every flag stays off. It does not
fall back to the environment variables.
