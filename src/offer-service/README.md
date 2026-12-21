# easyTradeOfferService

A Node.js/Express service that acts as the public-facing API for product and package information, and for new user registration. It primarily exists to serve the aggregator service, acting as the gateway between it and the internal backend services (db-adapter for products/packages, user-service for signup).

## Technologies used

- Node.js + TypeScript
- Express 5
- gRPC (via `@grpc/grpc-js`) for db-adapter communication
- OpenFeature (feature flag evaluation)
- Winston (structured logging)

## Local development

### Build and run in Docker

```bash
make build services=offer-service      # build the image from local source
make redeploy services=offer-service   # rebuild and recreate it in the running stack
```

`make` handles the build context and the shared `src/proto/` definitions for you. Run
`make help` for every target.

### Build TypeScript locally

```bash
npm install
npm run generate:proto   # generates gRPC client code from proto files
npm run build            # compiles to ./dist
npm start                # runs ./dist/app.js
```

## Proto code generation

The service uses gRPC to communicate with the db-adapter service. Proto files live in `../proto/` and are compiled by:

```bash
npm run generate:proto
```

This generates TypeScript client classes in `src/proto/` (which are gitignored and regenerated on each build).

## Environment variables

| Variable                       | Default                    | Description                                  |
| ------------------------------ | -------------------------- | -------------------------------------------- |
| `DB_ADAPTER_ADDRESS`           | `localhost:50051`          | Host and port of the db-adapter gRPC service |
| `USER_SERVICE_ADDRESS`         | `http://localhost:8080`    | Full URL of user-service                     |
| `DT_FM_SDK_KEY`                | —                          | Dynatrace Feature Management SDK key. When unset, flags come from the `ENABLE_*` variables. See [Feature Management setup](../../docs/feature-management/index.md) |
| `ENABLE_ERGO_AGGREGATOR_SLOWDOWN` | `false`                 | Only when `DT_FM_SDK_KEY` is unset: turn the problem pattern on at startup. See [Without Feature Management](../../docs/feature-management/index.md#without-feature-management) |
| `DT_FM_CONFIG_ORIGIN`          | Dynatrace CDN              | Optional: where flag configuration is fetched from |
| `DT_FM_METRICS_ORIGIN`         | Dynatrace                  | Optional: where flag evaluation metrics are sent |

See [`offer-service.http`](./offer-service.http) for ready-to-run example requests covering all endpoints.
