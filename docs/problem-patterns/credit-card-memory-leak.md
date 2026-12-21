# CreditCardMemoryLeak

| | |
|---|---|
| Flag ID | `credit_card_memory_leak` |
| Default | off (`ENABLE_CREDIT_CARD_MEMORY_LEAK`) |
| Blast radius | The `credit-card-order-service` container |
| Time to visible effect | Heap growth within a minute; first out-of-memory restart after about an hour at the default rate |

## What the user sees

Nothing at first. Requests keep working while the heap of `credit-card-order-service`
climbs in a straight line. As the heap fills, garbage collection runs more and more
often. When there is no room left, the JVM throws `OutOfMemoryError: Java heap space`
and exits, and Kubernetes restarts the container (reason `Error`, exit code 3). While
it restarts, the Credit Card tab fails.

Because the flag stays on, the leak starts again after every restart. The heap chart
shows a sawtooth and the restart count keeps rising until the flag is turned off.

This pattern produces a **memory leak and out-of-memory restarts** rather than an
exception or a slowdown. The log names the error, not the code that holds the memory,
so finding the cause takes memory profiling.

## Flow

```mermaid
sequenceDiagram
    participant T as OrderSnapshotCache tick (every 15 s)
    participant F as feature-flag-service
    participant H as JVM heap
    participant K as Kubernetes

    loop every 15 s
        T->>F: is credit_card_memory_leak enabled?
        F-->>T: true
        T->>H: cache another batch of order snapshots (never evicted)
    end
    Note over H: heap grows, GC runs more and more often
    H->>K: OutOfMemoryError, JVM exits (exit 3)
    K-->>K: restart the container
```

## How it is implemented

`OrderSnapshotCache` runs a background tick every 15 seconds on its own thread. While
the flag is on, each tick calls `cacheOrderSnapshots`, which adds 64 KB order snapshots
to a `static` list that nothing evicts:

```java
if (openFeatureAPI.getClient().getBooleanValue(FLAG_ID, false)) {
    cacheOrderSnapshots();
} else if (!SNAPSHOTS.isEmpty()) {
    SNAPSHOTS.clear();
}
```

The leak runs whether or not there is traffic, so its rate is predictable.

While the flag is on, a second task runs every second on the same thread and calls
`recalculateOrderTotals`, which fills scratch buffers and drops them right away. This
short-lived garbage is not part of the leak. It keeps the JVM collecting garbage several
times a minute, as in a busy service, so the leak stands out more clearly.

The service runs with a heap sized to half its container memory limit
(`-XX:MaxRAMPercentage=50`, set in `JAVA_TOOL_OPTIONS`), which leaves room for
non-heap memory. With `-XX:+ExitOnOutOfMemoryError` the JVM exits when the heap is full
instead of carrying on in a broken state, so Kubernetes restarts it.

| Setting | Where | Default | Effect |
|---|---|---|---|
| `MEMORY_LEAK_MB_PER_MINUTE` | `credit-card-order-service` env | `5` | How fast the heap grows while the flag is on. The default runs out of heap about once an hour; 120 gets there in about 3 minutes |
| `MEMORY_LEAK_CHURN_MB_PER_MINUTE` | `credit-card-order-service` env | `600` | Short-lived garbage allocated while the flag is on. With the default heap it gives 7 or more collections a minute through the whole cycle (more while the heap is still small) and doesn't change the restart interval; `0` turns it off |
| `-XX:MaxRAMPercentage=50` in `JAVA_TOOL_OPTIONS` | `credit-card-order-service` env | set | Caps the heap at half the memory limit |
| `-XX:+ExitOnOutOfMemoryError` in `JAVA_TOOL_OPTIONS` | `credit-card-order-service` env | set | Exits on `OutOfMemoryError`, so Kubernetes restarts the service |
| `resources.limits.memory` | Helm values | `650Mi` | The memory limit the heap size is derived from |
| `livenessProbe.timeoutSeconds`, `livenessProbe.failureThreshold` | Helm values | `5`, `30` | With a nearly full heap the JVM spends its time in garbage collection and answers `/livez` slowly, for about 100 seconds before the `OutOfMemoryError` or longer. The probe fails only after 5 minutes (30 failures every 10 seconds), so the out-of-memory exit restarts the container, not the probe |
| `readinessProbe.timeoutSeconds`, `readinessProbe.failureThreshold` | Helm values | `5`, `60` | Same 5 minutes, so the pod stays in the service while the heap fills up |

`compose.dev.yaml` sets the same JVM options and a `650m` memory limit, so the pattern
behaves the same locally.

## Turning it off

Turning the flag off makes the next tick drop every cached snapshot, so the memory is
freed without a restart.

## Scope

Only `credit-card-order-service` is affected. Other services keep working, except for
whatever calls credit-card-order-service while its container is restarting.

## Source

- `src/credit-card-order-service/src/main/java/com/dynatrace/easytrade/creditcardorderservice/OrderSnapshotCache.java`
- `helm/easytrade/values.yaml` (`credit-card-order-service.env`)
