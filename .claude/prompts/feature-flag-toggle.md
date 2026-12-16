---
description: Toggle EasyTrade problem patterns (DbNotResponding, ErgoAggregatorSlowdown, FactoryCrisis, HighCpuUsage, …) in Dynatrace Feature Management
---

# Toggle Problem Pattern

Use this prompt to enable or disable one of EasyTrade's problem patterns.

## Where the flags live

Every problem pattern is a boolean flag in **Dynatrace Feature Management**. Toggle it in
the Feature Management app; services pick up the change within about 10 seconds. There
is no EasyTrade API for changing flags. See `docs/feature-management/index.md` for the
flags to create and how EasyTrade gets its SDK key.

Without an SDK key (`DT_FM_SDK_KEY` unset), each flag is set at deploy time by its
`ENABLE_*` variable (`ENABLE_` plus the flag key in upper case, e.g.
`ENABLE_HIGH_CPU_USAGE=true make start`; Helm: `--set global.featureFlags.highCpuUsage=true`).
It is read once at startup, so changing it means a redeploy.

## Flag keys

| Pattern | Flag key |
|---|---|
| `DbNotResponding` | `db_not_responding` |
| `ErgoAggregatorSlowdown` | `ergo_aggregator_slowdown` |
| `FactoryCrisis` | `factory_crisis` |
| `HighCpuUsage` | `high_cpu_usage` |
| `CreditCardMeltdown` | `credit_card_meltdown` |
| `CreditCardMemoryLeak` | `credit_card_memory_leak` |
| `CreditCardValidation` | `credit_card_validation` |

## Expected behavior by pattern

| Pattern | Effect | Dynatrace problem trigger |
|---|---|---|
| `DbNotResponding` | No new trades — DB throws errors | ~20 min run |
| `ErgoAggregatorSlowdown` | 2 aggregators slow → stop sending; 40% traffic drop | 15–20 min |
| `FactoryCrisis` | No new cards → third-party blocks credit card orders | On next order attempt |
| `HighCpuUsage` | Broker-service slowdown + high CPU; K8s adds CPU limit | Immediately |
