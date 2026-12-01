# Feature Management setup

> **Audience:** Anyone deploying EasyTrade who wants to turn problem patterns on and off.

EasyTrade's feature flags live in **Dynatrace Feature Management**. Each service that
reads a flag uses the [Dynatrace OpenFeature provider](https://github.com/orgs/Dynatrace/repositories?q=openfeature)
for its language. The provider fetches the flag configuration for one SDK key and
evaluates flags inside the service, so turning a flag on or off needs no restart or
redeploy.

Without an SDK key, EasyTrade still runs normally. Every flag uses its code default,
so all problem patterns stay off.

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
