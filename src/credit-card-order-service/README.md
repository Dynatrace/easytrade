# easyTradeCreditCardOrderService

A java service that lets the user order/remove a credit card for their account. All the manufacturing and delivery will be handled by an unmonitored third party service. The card information is stored in the database.

## Technologies used

- Java 21
- Docker
- gRPC (db-adapter)

## Environment variables

| Variable                         | Description                                        |
| -------------------------------- | -------------------------------------------------- |
| `DB_ADAPTER_ADDRESS`             | Address of the db-adapter gRPC service (`host:port`) |
| `THIRD_PARTY_SERVICE_ADDRESS`    | URL of the third-party manufacturer service        |
| `DT_FM_SDK_KEY`                  | Dynatrace Feature Management SDK key. When unset, flags come from the `ENABLE_*` variables. See [Feature Management setup](../../docs/feature-management/index.md) |
| `ENABLE_CREDIT_CARD_MELTDOWN`, `ENABLE_CREDIT_CARD_MEMORY_LEAK` | Only when `DT_FM_SDK_KEY` is unset: turn the problem pattern on at startup (default `false`). See [Without Feature Management](../../docs/feature-management/index.md#without-feature-management) |
| `DT_FM_CONFIG_ORIGIN`            | Optional: where flag configuration is fetched from (default: Dynatrace CDN) |
| `DT_FM_METRICS_ORIGIN`           | Optional: where flag evaluation metrics are sent (default: Dynatrace) |
| `WORK_DELAY`                     | Initial delay (ms) before WorkScheduler starts     |
| `WORK_RATE`                      | Base rate (ms) for WorkScheduler polling           |

## Local build instructions

```bash
make build services=credit-card-order-service      # build the image from local source
make redeploy services=credit-card-order-service   # rebuild and recreate it in the running stack
```

`make` handles the build context and the shared `src/proto/` definitions for you. Run
`make help` for every target.

To build and test without Docker, run `./gradlew build` in this directory.

