# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

ClutterStock is a home inventory management system — a full-stack web app for tracking items organized by location and room. The backend is ASP.NET Core 11 (Minimal APIs + EF Core + PostgreSQL) and the frontend is React 19 with React Router 7 (SSR enabled), TypeScript, and TailwindCSS 4.

## Build & Development Commands

### Backend (.NET)

```bash
dotnet build backend/ClutterStock.slnx
dotnet watch run --project backend/src/Api/Api.csproj   # dev server on :8081
dotnet test backend/ClutterStock.slnx
dotnet test backend/tests/Api.Tests/Api.Tests.csproj --filter "TestName"  # single test
dotnet run --project backend/src/Migrator/Migrator.csproj -- <connection-string>
```

### Frontend (Node)

```bash
cd frontend
npm run dev          # dev server on :5173
npm run build
npm run start        # production SSR server
npm test             # Vitest unit tests
npm test -- app/features/items.test.ts   # single test file
npm run lint
npm run lint:fix
npm run coverage:ci
npm run openapi-typescript  # regenerate types from backend OpenAPI (run after backend changes)
```

```bash
cd e2e
npm test             # Playwright E2E tests (needs the scripts/e2e-up.sh stack)
npm run load         # Artillery load test
npm run lint
npm run typecheck
```

## Architecture

### Backend

The backend uses a **CQRS-like feature pattern** with Minimal APIs:

- `Domain/Features/{Feature}/{Operation}/` — each feature operation has a command/query record, a handler, and an endpoint class implementing `IEndpoint`
- Endpoints are **auto-discovered by a source generator** (`EndpointGenerator`) — no manual route registration needed; just implement `IEndpoint`
- `EntityRecordGenerator` source generator auto-generates entity records from entity definitions in the `Entities` project
- `Contracts/` — shared request/response DTOs published as a NuGet package; the frontend consumes the OpenAPI spec generated from these

**Key projects:**
- `Api/` — entry point, startup, middleware
- `Domain/` — business logic, feature handlers
- `Domain.Abstractions/` — the contracts Infrastructure implements (`IAppDbContext`, `IItemChangeNotifier`/`ItemChange`, `MissingReferenceException`); no ASP.NET Core dependency, so Infrastructure and the Migrator run on the plain .NET runtime. Don't make Infrastructure reference `Domain`
- `Infrastructure/` — EF Core `ApplicationContext`, migrations, entity configurations
- `Entities/` — domain entity definitions
- `Migrator/` — standalone CLI for applying migrations (`runtime` chiseled image); `--target <migration>` migrates up or down to one migration as a manual step (see `deploy/README.md`)

**Database:** PostgreSQL (via Npgsql/EF Core). Connection string configured via `ConnectionStrings:ClutterStock` in app settings or environment. Migrations live in `Infrastructure/Database/Migrations/`. Fluent API config in `Infrastructure/Database/Configurations/`.

### Frontend

Feature-based layout mirroring the backend domains (items, locations, rooms):

- `app/features/{feature}/` — route loaders/actions, form components, list components
- `app/api/` — OpenAPI-generated TypeScript types (`types.ts`) and HTTP client; **regenerate after backend API changes** with `npm run openapi-typescript`
- `app/routes/` — React Router route definitions; includes `auth.signin`, `auth.callback`, `auth.signout` for OIDC flow
- `app/lib/oidc.server.ts` — server-side OIDC/PKCE helpers (discovery, auth URL generation, token exchange, refresh)
- `app/lib/session.server.ts` — Redis-backed server-side session management (7-day TTL, `clutterstock_sid` cookie)
- `app/lib/redis.server.ts` — shared Redis client singleton (`REDIS_URL` env var)
- `app/lib/theme.ts` — `useTheme()` hook; themes: `system`, `tui`, `win98`, `cde`
- `app/otel/` — OpenTelemetry instrumentation (NodeSDK for SSR, web SDK for browser)

React Router SSR is enabled by default. Loaders/actions run server-side; browser bundle is hydrated on the client.

### Authentication

OIDC/PKCE flow against Authelia (`auth.wsh.no`). The SSR server handles the full OAuth dance server-side — no tokens ever reach the browser. Sessions are stored in Redis and identified by a `clutterstock_sid` HttpOnly cookie. The access token is attached to backend API calls in server-side loaders.

**Auth routes:** `GET /auth/signin` → redirects to Authelia → `GET /auth/callback` → sets session cookie → `GET /auth/signout` → clears session + Authelia end-session redirect.

### Contract Sync

The backend OpenAPI spec is the source of truth for the frontend's API types. After changing backend DTOs or endpoints, regenerate frontend types:

```bash
# Ensure backend dev server is running, then:
cd frontend && npm run openapi-typescript
```

## Deployment

`deploy/` holds the Kubernetes workload manifests (API with the migrator as its initContainer,
frontend, Ingress). Release builds (`container.yml`, dispatched by `tag-and-release.yml`) build the
three images, render `deploy/` with them pinned to `tag@digest`, and push a signed OCI artifact
`ghcr.io/hwinther/clutterstock/manifests:<version>` that Flux in hwinther/proxmox deploys. Env values
come from the cluster via `${VAR}` substitution; `deploy/README.md` is the contract, and CI fails on
an undocumented variable. Migrations must stay backward compatible with the previous release
(expand/contract): the migrator runs before the new API starts, while old pods may still serve.

## Testing

**Backend tests** run on **xUnit v3** with **Microsoft.Testing.Platform (MTP)** — coverage is collected via **`coverlet.MTP`** (no `coverlet.collector` / VSTest needed). Filter syntax is the MTP form, e.g. `dotnet test --project ... -- --filter-method "*ItemsApiTests*"` (note the `--` separator and `--filter-method` flag, not `--filter "FullyQualifiedName~..."`).

Integration tests use the `WebApplicationFactory` pattern with a real PostgreSQL **Testcontainer** (no in-memory provider). The factory in `tests/Api.Tests/Infrastructure/ClutterStockApiFactory.cs` starts a `postgres:16-alpine` container in `IAsyncLifetime.InitializeAsync` and injects the container's connection string via `builder.UseSetting("ConnectionStrings:ClutterStock", ...)` — `ConfigureAppConfiguration` is too late because `Program.cs` reads the connection string before `Build()`. Each test gets a clean slate via `ResetDatabaseAsync()` (TRUNCATE … RESTART IDENTITY CASCADE), not by re-running migrations. Docker must be available on the test host.

**Frontend unit tests** use Vitest with MSW for API mocking. Test setup is in `app/test/setup.ts`. Coverage uses V8 provider (Cobertura/LCOV output).

**E2E tests** use Playwright against the full running stack and follow the **Page Object Model** pattern — page classes live under `e2e/tests/pages/` and are exposed to specs via the `home` fixture in `e2e/tests/fixtures.ts`; specs use `await home.<thing>()` instead of raw locators. Authentication is handled by a setup fixture (`e2e/tests/auth.setup.ts`) that logs in through Authelia with TOTP/2FA — requires `E2E_USERNAME`, `E2E_PASSWORD`, and `E2E_OTP_SECRET` env vars (see `e2e/.env.test.sample`). Auth state is cached in `e2e/playwright/.auth/`. `e2e/` is its own npm package on `@wshno/playwright-config`, which pins Playwright and supplies the shared defaults; the frontend has no Playwright dependency.

**Local E2E stack** comes up via `scripts/e2e-up.sh` which builds api/migrator/frontend container images locally (no GHCR push) and starts `docker-compose.e2e.yml`. Host ports are deliberately mapped to mimic the dev URLs already baked into the frontend image and hardcoded in tests: frontend `5173:3000`, api `5155:8081`. The script supports remote docker contexts (ssh:// or tcp:// with `--ssh-host`) by tunnelling the docker socket and the two app ports over a single SSH master. The `signout` Playwright project depends on the `chromium` project — sign-out destroys the shared Redis session keyed by `playwright/.auth/user.json`, so it must run last.

**E2E in CI** is split into two workflows:
- `pr-e2e.yml` — fast smoke on PRs and main pushes. Builds api/migrator/frontend via the reusable `build-image-dotnet.yml` / `build-image-docker.yml` workflows, which push a `pr-<N>-<sha7>` staging tag on same-repo PRs (Dependabot PRs and main pushes fall back to a workflow artifact). `scan-image.yml` runs Grype next to e2e. A fourth image, `e2e` (`e2e/Dockerfile`: the specs and npm packages on `ghcr.io/wshno/playwright-config:<version>`, the version read from `e2e/package-lock.json` by the `e2e-base` job), is built the same way, and `playwright-e2e.yml` runs it as the `playwright` service of `docker-compose.e2e.yml` (`--profile e2e run --rm playwright`, host networking so the app's origin stays `localhost:5173`) against the digest-pinned app images, with no Node or browsers on the runner, and posts the `e2e-results` PR comment. Locally the same: `docker compose -f docker-compose.e2e.yml up -d --wait`, then `docker compose -f docker-compose.e2e.yml --profile e2e run --rm playwright`. and the `deploy-feature` label promotes the staging digest with `image-push.yml` and deploys a preview. On a push to main the same push jobs and the `manifests` job run unconditionally, tagging images and the manifest artifact `main-<sha7>` plus the moving `main` (not GitVersion's MajorMinorPatch, which is the next release's tag). `:latest` comes only from release tag builds (the highest stable release), not from main.
- `nightly-preview.yml` — `cron: '0 1 * * *'` + workflow_dispatch. Deploys `manifests:main` (the last main merge that passed CI) to an ephemeral preview env `clutterstock-nightly.preview.wsh.no` via `gitops-preview-upsert.yml` with `pr_number: nightly`, runs the whole `e2e/` suite against it with `playwright-e2e.yml` (`base_url`, no compose) inside `ghcr.io/wshno/playwright-config:<version>` (chromium-headless-shell baked in; the tag is read from `@wshno/playwright-config` in `e2e/package-lock.json`, so a package bump moves the image too), then tears it down. It tears down first and waits for the host to disappear, so the env is always built from scratch. Exercises what compose can't: the NAXSI edge, Traefik/TLS, Authelia, Flux's signature check, Kyverno secret clones, a fresh CNPG database and the network policies. A scheduled failure opens or comments on an issue labelled `nightly-preview`; the next green run closes it.
- `nightly-e2e.yml` — `cron: '0 3 * * *'` + workflow_dispatch. Pulls the same `docker-compose.e2e.yml` stack but resolves images as `:main` (the last merge, so the app matches the suite from main; `:latest` is the highest release), and adds the `allure-playwright` reporter output. Generates the Allure 3 report with cross-run history. Pushes two `FROM scratch` images to GHCR on `success() || failure()`: `allure-history:latest` (single `history.jsonl`, the trend's persistent state — never checked into git) and `allure-report:latest` (the rendered HTML). The daily catches Authelia drift, loose-tag upstream drift (`postgres:16-alpine`, `redis:7-alpine`, `ubuntu-latest`), and accumulates flake-rate signal. `api-docs-pages.yml` pulls `allure-report:latest` on release runs and embeds it under `/e2e-allure/` on the Pages site.

**Load tests** (Artillery + Playwright engine) live in `e2e/load/` (`clutterstock.yml` + `scenarios/home.ts`) and are driven via `npm run load` from `e2e/`. They reuse the same `docker-compose.e2e.yml` stack and the cached `playwright/.auth/user.json` produced by the Playwright `setup` project — every Artillery VU replays that single Authelia session rather than logging in fresh, so the test does not hammer Authelia. The `.github/workflows/load-test.yml` workflow is `workflow_dispatch` only (inputs: `image_tag`, `arrival_rate`, `duration_sec`) and uploads `load-report.json` + `load-report.html` as artifacts; no cron, no PR gate. Real-browser VUs are heavy — keep peak concurrency under ~15 on GitHub-hosted runners.

## Key Conventions

- **Nullable enabled** everywhere in C#; treat warnings as errors (`Directory.Build.props`)
- **EditorConfig** enforces style — run ReSharper cleanup or check `.editorconfig` before committing
- `IEndpoint` implementations are discovered automatically — do not register routes manually
- OpenAPI documentation is auto-generated from endpoint metadata and XML comments
- **Endpoint response types**: declare only endpoint-specific responses in the `Results<...>` typed signature (e.g. `Ok<T>`, `Created<T>`, `NotFound`, `NoContent`). Cross-cutting responses — `400` (validation), `401`, `403`, `500` — are advertised globally by `GlobalResponsesOperationFilter` (`backend/src/Api/Filters/GlobalResponsesOperationFilter.cs`); do not duplicate them per-endpoint
- **Handler outcomes**: handlers return domain outcomes, not ASP.NET result types. The C# 15 unions in `Domain/Abstractions/Outcomes.cs`: `Found<T>` (entity or `EntityNotFound`), `AddOutcome<T>` (entity or `MissingReference`), `UpdateOutcome<T>` (entity, `EntityNotFound` or `MissingReference`) and `DeleteOutcome` (`Deleted`, `EntityNotFound` or `HasContents`); one feature's own outcome lives beside its handler (`UpdateItemOutcome`). The endpoint maps them to its `Results<...>` with a switch expression that lists every case and no `_` arm, so a new case fails the build (CS8509, warnings are errors) until each endpoint handles it. Expected database outcomes are caught in the handler around `SaveChangesAsync`, only where they can happen: `DbUpdateConcurrencyException` (row deleted after it was loaded) becomes `EntityNotFound`, and `MissingReferenceException` (thrown by `ApplicationContext` for a foreign key that points nowhere) becomes `MissingReference`, which `ToValidationProblem()` turns into the same 400 shape as DataAnnotations errors. `RowInUseException` (a delete that would orphan nested items) becomes `HasContents`, a 409 `ConflictProblem`. Exception handlers in `Api/ExceptionHandlers` are only for unexpected failures
- **Item placement**: an item is directly in a room (`RoomId`) or inside another item (`ParentItemId`), never both or neither. Never store the room of a nested item: derive it (`PlacedItem.EffectiveRoomId`). Change `ParentItemId` only inside `IAppDbContext.BeginItemMoveAsync`, which keeps concurrent moves from forming a cycle
- **Item change events**: `ItemChange` is a `closed` record with `ItemCreated`/`ItemUpdated`/`ItemDeleted`; the Redis wire name (`item.created`, ...) is mapped in `RedisItemChangeNotifier.WireType`
- **Validation**: enabled via `builder.Services.AddValidation()`. Put `System.ComponentModel.DataAnnotations` attributes on `Contracts/` request records using the `[property: ...]` target (e.g. `[property: Range(1, int.MaxValue)] int RoomId`) and on `[FromRoute]` id parameters. Don't write manual `if (request.X is invalid) return BadRequest(...)` checks in handlers — let the validation pipeline produce the `HttpValidationProblemDetails` response
- **ProblemDetails enrichment**: `requestId` (TraceIdentifier) and `traceId` (OTel activity id) are added to every problem-details response in `Program.cs`; lean on this for support/debugging instead of logging the correlation id separately
- Frontend env vars in `frontend/.env`: `VITE_API_URL`, `VITE_OIDC_AUTHORITY`, `VITE_OIDC_CLIENT_ID`, `REDIS_URL`, `PUBLIC_ORIGIN` (optional, defaults to request origin)
- Backend listens on port **8081** (HTTP) by default in development
- Observability: OTLP HTTP exporter for traces/metrics/logs; service names `clutterstock-frontend-ssr` and `clutterstock-frontend-web`
- Multi-theme UI: themes are set via `data-theme` attribute on `<html>`; supported values are `tui`, `win98`, `cde`, `system`
