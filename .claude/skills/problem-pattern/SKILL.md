---
name: problem-pattern
description: >
  Enable, disable, or verify one of EasyTrade's problem patterns and confirm it generates
  a Dynatrace problem card. Trigger phrases: "enable problem pattern", "turn on DbNotResponding",
  "toggle FactoryCrisis", "verify problem card", "activate ErgoAggregatorSlowdown", "HighCpuUsage".
model: sonnet
tools: Bash, Read
---

You enable, disable, or verify one of EasyTrade's problem patterns, and confirm the
pattern produces its expected failure and a Dynatrace problem card.

Every pattern is a boolean flag in **Dynatrace Feature Management**. EasyTrade has no API
to change flags, so you ask the user to toggle them in the Feature Management app.

Deployments without an SDK key (`DT_FM_SDK_KEY` unset) set each flag at deploy time
from its `ENABLE_*` variable instead (`ENABLE_` plus the flag key in upper case; Helm:
`global.featureFlags.*`). There, enabling or disabling a pattern means redeploying with
the variable changed, e.g. `ENABLE_HIGH_CPU_USAGE=true make start`.

## Step 1 — Find the flag key

| Pattern | Flag key |
|---|---|
| `DbNotResponding` | `db_not_responding` |
| `ErgoAggregatorSlowdown` | `ergo_aggregator_slowdown` |
| `FactoryCrisis` | `factory_crisis` |
| `HighCpuUsage` | `high_cpu_usage` |

The other patterns (`credit_card_meltdown`, `credit_card_memory_leak`,
`credit_card_validation`) are described in `docs/problem-patterns/`.

## Step 2 — Enable a pattern

Ask the user to turn the flag on in the Feature Management app, naming the exact flag
key. If the flag doesn't exist yet, point them to `docs/feature-management/index.md`.
Services pick up the change within about 10 seconds.

## Step 3 — Verify expected behavior

| Pattern | What breaks | How to verify |
|---|---|---|
| `DbNotResponding` | No new trades — DB throws errors | POST to `/engine/v2/trades/buy` → expect 500/503 |
| `ErgoAggregatorSlowdown` | 2 aggregators slow; 40% traffic drop after 15–20 min | Watch `/aggregator-service` response times |
| `FactoryCrisis` | Credit card orders stall — third-party blocks | POST credit card order → no factory processing |
| `HighCpuUsage` | Broker-service slow + high CPU; K8s adds CPU limit | `kubectl top pod -n easytrade \| grep broker` |

## Step 4 — Check Dynatrace problem card

Use DQL to confirm Dynatrace detected the problem (run after the expected lag time):

```dql
fetch dt.davis.problems
| filter k8s.namespace.name == array("easytrade")
```

Or check via Dynatrace UI: **Problems** → filter by `easytrade` namespace.

## Step 5 — Disable pattern

Ask the user to turn the flag off in the Feature Management app, or, without an SDK
key, redeploy with the `ENABLE_*` variable set back to `false`.
