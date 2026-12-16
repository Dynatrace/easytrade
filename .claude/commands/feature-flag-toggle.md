---
description: Enable or disable an EasyTrade problem pattern in Dynatrace Feature Management
argument-hint: "[pattern-name] [enable|disable]"
---

Toggle the EasyTrade problem pattern given in $ARGUMENTS (a pattern name, and optionally
"enable" or "disable" — default to enabling if the state isn't specified).

1. Find the flag key for the requested pattern:

   | Pattern | Flag key |
   |---|---|
   | `DbNotResponding` | `db_not_responding` |
   | `ErgoAggregatorSlowdown` | `ergo_aggregator_slowdown` |
   | `FactoryCrisis` | `factory_crisis` |
   | `HighCpuUsage` | `high_cpu_usage` |
   | `CreditCardMeltdown` | `credit_card_meltdown` |
   | `CreditCardMemoryLeak` | `credit_card_memory_leak` |
   | `CreditCardValidation` | `credit_card_validation` |

2. Flags live in Dynatrace Feature Management, and EasyTrade has no API to change them.
   Ask the user to set the flag to the requested state in the Feature Management app,
   naming the exact flag key. If the flag doesn't exist yet, point them to
   `docs/feature-management/index.md`.

   If the deployment has no SDK key (`DT_FM_SDK_KEY` unset), the flag comes from its
   `ENABLE_*` variable instead: `ENABLE_` plus the flag key in upper case, e.g.
   `ENABLE_HIGH_CPU_USAGE`. It is read once at startup, so changing it means a redeploy:
   - Compose: `ENABLE_HIGH_CPU_USAGE=true make start` (recreates the affected containers)
   - Helm: `helm upgrade easytrade helm/easytrade -n easytrade --reuse-values --set global.featureFlags.highCpuUsage=true`

3. Once the user confirms, services pick up a Feature Management change within about
   10 seconds, or as soon as the redeployed services start. Check the pattern's effect
   (see `docs/problem-patterns/`).

4. Report the expected effect and Dynatrace trigger lag:

   | Pattern | Effect | Dynatrace problem trigger |
   |---|---|---|
   | `DbNotResponding` | No new trades — DB throws errors | ~20 min run |
   | `ErgoAggregatorSlowdown` | 2 aggregators slow → stop sending; 40% traffic drop | 15–20 min |
   | `FactoryCrisis` | No new cards → third-party blocks credit card orders | On next order attempt |
   | `HighCpuUsage` | Broker-service slowdown + high CPU; K8s adds CPU limit | Immediately |
   | `CreditCardMeltdown` | Credit Card tab errors (division by zero) | — |
   | `CreditCardMemoryLeak` | Heap grows until OOM restarts | — |
   | `CreditCardValidation` | Deposits/withdrawals validated by the mainframe; invalid cards rejected with 400 | — |
