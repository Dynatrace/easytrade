<!-- SYNC NOTICE. This file is the primary context source for Claude Code.
     Rules files live in .claude/rules/ — load automatically when editing matching files.
     .github/copilot-instructions.md holds the Dynatrace/DQL guidance for Copilot. -->

# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.
Detailed per-language conventions live in `.claude/rules/`.

## What is EasyTrade

Fake stock-broking demo application for Dynatrace showcases. 11 microservices communicate over REST (mostly JSON; some services also accept XML). All traffic routes through an nginx reverse proxy (`reverse-proxy`) on port 80.

State lives in one `db` service. `db-adapter` is the only component that holds a database connection — every other service reaches it over gRPC on port `50051` using the shared contracts in `src/proto/` (see `src/proto/ADAPTER_SERVICES.md`). The backend is chosen with `DB_TYPE`/`DB_URL` in `.env`: **MSSQL by default**, Postgres supported as an alternate.

## Tech stacks

| Stack | Services |
|---|---|
| Java 21 / Spring Boot / Gradle | `credit-card-order-service` |
| Go + Go Modules | `background-service`, `db-adapter`, `pricing-service`, `user-service` |
| TypeScript / Node.js / npm | `frontend` (React + Vite), `loadgen`, `offer-service` (Express) |
| C# / .NET 10 | `broker-service` |
| Config only | `reverse-proxy` (nginx), `db` (MSSQL and Postgres) |

Key roles:
- `pricing-service`: read-only REST price API (Gin); reads prices from `db-adapter` over gRPC
- `background-service`: consolidates four former services into one Go binary — see `src/background-service/README.md`. Sub-components: synthetic traffic generation, pricing candle generation + DB cleanup, credit-card manufacture/courier simulation + its `/v1/manufacturer` and `/version` HTTP endpoints, and a Kubernetes-only chaos-pattern controller (ex-`problem-operator`, `k8s.io/client-go`, gated on `POD_NAMESPACE` so it no-ops outside Kubernetes — not present in `compose.yaml`)
- `broker-service`: core trading engine; feature-flag-driven middleware (`HighCpuUsageMiddleware`, `CreditCardValidationMiddleware`)

## Build & test per stack

**Java (run from service directory):**
```bash
./gradlew build        # compile + test
./gradlew test         # tests only
./gradlew test --tests "com.dynatrace.easytrade.SomeTest"  # single test
```

**Go (run from service directory):**
```bash
go build .
go test ./...
go test ./path/to/pkg -run TestName
```

**Generated gRPC code is not committed.** Services that talk to `db-adapter`
(`background-service`, `db-adapter`, `pricing-service`, `user-service`, `offer-service`)
each have a `generate-proto.sh` that compiles `src/proto/*.proto` into a local `proto/` dir.
Run it before building outside Docker, and again after editing any `.proto`:
```bash
make install-proto-tools   # one-time: protoc + Go plugins + npm deps
make generate-proto        # all services; generate-proto.sh in one service dir for just that one
```
`offer-service`'s `npm run build` already runs codegen.

**TypeScript/Node.js (run from service directory):**
```bash
npm install
npm run build              # tsc / vite build
npm run lint               # eslint (all three)
npx vitest --run           # frontend only; `npm test` starts vitest in watch mode
npx vitest --run -t "name" # single frontend test
```
`loadgen` and `offer-service` have no test suite.

**C# / .NET:**
```bash
# Run from the solution directory: src/<service>/
dotnet build
dotnet test                        # runs xunit tests in test/ project
dotnet test --filter "FullyQualifiedName~SomeTest"
```
Solution paths: `src/broker-service/`.

## Running locally

Use the root `Makefile` (`make help` lists every target):
```bash
make start                                          # all services, built from local source (compose.dev.yaml)
make start services="frontend reverse-proxy background-service"   # subset
make build [services=NAME]                          # rebuild images; omit services= to build all
make redeploy services=NAME                         # rebuild + recreate one service after a code change
make stop
make clean                                          # stop + delete volumes (resets the DB) and local images
```

Every compose target takes an optional `services=` (a single name or a quoted,
space-separated list). Omitting it means *all services*. `restart` and `redeploy`
require it. `SERVICES=` works as an alias.

Or directly:
```bash
docker compose -f compose.dev.yaml up -d
docker compose up          # uses pre-built images from registry (compose.yaml)
```
`make start-remote` is the Makefile equivalent of the second form.

App available at `http://localhost`. Dev credentials: `james_norton/pass_james_123` or `demouser/demopass`. Each service has a `<service>.http` file in its directory with sample requests (used by the `local-dev-and-smoke-test` skill).

Frontend dev server runs on port 3000 (`npm run dev` in `src/frontend/`). API calls go through nginx in production; in dev mode they must be routed manually or via the full compose stack.

## Dependency management & vulnerability fixes

`credit-card-order-service` is currently the only Java service. Transitive dep bumps go in a marked block in its `build.gradle`:
```groovy
// -- not direct dependencies but need bumps to patch vulns
// -- can be removed once the parent packages upgrade
```
Apply the same bump to **all** affected `build.gradle` files in one pass.

For Go, stdlib vulns require bumping the `go` directive in `go.mod`, the builder image tag+digest in `Dockerfile`, then running `go mod tidy`.

For Node, use `overrides` in `package.json` to pin transitive deps; run `npm install` after.

## Feature flags / problem patterns

Feature flags control seven problem patterns (`DbNotResponding`, `ErgoAggregatorSlowdown`, `FactoryCrisis`, `HighCpuUsage`, `CreditCardMeltdown`, `CreditCardMemoryLeak`, `CreditCardValidation`). Flags live in **Dynatrace Feature Management**; toggle them in the Feature Management app. Flag keys are snake_case (`db_not_responding`, `ergo_aggregator_slowdown`, `factory_crisis`, `high_cpu_usage`, `credit_card_meltdown`, `credit_card_memory_leak`, `credit_card_validation`), not the PascalCase names — see `docs/feature-management/index.md`.

The four flag-reading services (`broker-service`, `background-service`, `credit-card-order-service`, `offer-service`) evaluate flags in-process with the Dynatrace OpenFeature provider, configured from `DT_FM_SDK_KEY` (optional `DT_FM_CONFIG_ORIGIN` / `DT_FM_METRICS_ORIGIN`). Without an SDK key, each service registers OpenFeature's in-memory provider filled once at startup from `ENABLE_*` env vars (e.g. `ENABLE_HIGH_CPU_USAGE=true`; Helm `global.featureFlags.*`), all `false` by default. With a key, `ENABLE_*` is ignored. Every flag service reads all seven `ENABLE_*` vars, and the compose files and Helm chart pass all seven to all four services. Never commit an SDK key: Helm reads it from a Secret (`global.featureManagement`), compose from the shell.

Use-case flags are separate from problem patterns and have no `ENABLE_*` variable (off without Feature Management): `trading_signals` (string `off`/`v1`/`v2`, broker-service, account ID as targeting key) and `quick_buy_order_limit` (number, max quick-buy order value, no limit when unset, broker-service, account ID as targeting key) — see `docs/use-cases/`.

## Dynatrace / Observability

Services are deployed on Kubernetes (namespace `easytrade`) and monitored by Dynatrace. See `.github/copilot-instructions.md` for DQL query patterns, metric keys, and problem investigation workflow; `AGENTS.md` covers the vulnerability remediation process. Monaco configurations live in `./monaco/`.

## Helm / Kubernetes

Via the Makefile (release and namespace both default to `easytrade`):
```bash
make k8s-install          # install/upgrade from the local chart in helm/easytrade
make k8s-install-remote   # install/upgrade from the published OCI chart
make k8s-uninstall
```
Add `values=helm/easytrade/values-postgres.yaml` to either install target to run on Postgres.
On Apple Silicon (e.g. Rancher Desktop) the published images are amd64-only and run under QEMU,
where MSSQL segfaults on startup; use the Postgres values file there, or enable Rosetta.
The service is `easytrade-reverse-proxy` on port **8080** (not 80): `kubectl port-forward -n easytrade svc/easytrade-reverse-proxy 8080:8080`.

Underlying commands:
```bash
helm install easytrade oci://europe-docker.pkg.dev/dynatrace-demoability/helm/easytrade \
  --create-namespace --namespace easytrade
helm uninstall easytrade -n easytrade
```

## Conventions

- NEVER commit secrets, tokens, or credentials — use environment variables
- NEVER use `fetch <metric-key>` for metric queries — use `timeseries` instead (`fetch` is valid for `dt.davis.problems`, `dt.entity.*` and other non-metric record types)
- Do NOT apply a dep bump to one `build.gradle` without applying it to all affected Java services
- Do NOT modify `compose.yaml` (pre-built registry images) when you mean `compose.dev.yaml` (local dev)
- Apply vulnerability fixes across all services in a single pass — partial updates leave the repo inconsistent

## Validation

Run the relevant build and lint command for the affected stack before declaring any task complete.
If the build or lint fails, fix the failure — do not skip or suppress.

## Self-Healing

If you encounter a pattern in the codebase that contradicts these instructions, flag the discrepancy before proceeding. If `.claude/rules/*.md` files have drifted from the actual codebase patterns, flag it.

## Instruction Sync

| Claude Code source | Mirror (if Copilot used) |
|---|---|
| `CLAUDE.md` | `.github/copilot-instructions.md` |
