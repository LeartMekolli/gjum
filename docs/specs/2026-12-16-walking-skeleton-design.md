# Walking skeleton: design

Date: 2026-12-16
Status: approved 2026-12-16

## Intent

The repo has rules and no code yet. Before the first feature (the evening log), we want the thinnest
version of Gjum that runs end to end, so every layer is proven once on its own:

```
Expo app ──generated TS client──▶ API GET /health ──▶ Postgres (Docker, started by Aspire)
                                     │
        Domain unit test + API integration test (Testcontainers)
        CI builds and tests api/ and mobile/
```

When this is done, the evening log only has to add the evening log. If something breaks there, it's
the feature, not the plumbing.

## Goals

- One command (`dotnet run` on the AppHost) starts Postgres in Docker and the API, wired together.
- `GET /health` reports whether the API can reach Postgres.
- The Expo app (web build for now) shows that status, calling the API through a client generated
  from the API's OpenAPI spec.
- A unit test project for `Domain` and an integration test project for the API, both green.
- One GitHub Actions pipeline that builds and tests both halves on every push and pull request.

## Non-goals (each comes with the feature that needs it)

- No EF Core, migrations or tables. The evening log brings them.
- No auth, no Hangfire, no outbox.
- No expo-sqlite, Drizzle or sync.
- No Azure deployment. That's the next step, done separately.
- No iOS simulator or physical phone setup. The skeleton must work on them later without changes
  to the API, but it's only run in the browser now.

## Anti-goals

- Placeholder code that exists only to "show" a layer (a fake domain class, a test that asserts
  `true`). Everything in the skeleton does a real job.
- Two ways to do one thing (Aspire and docker-compose; hand-written fetch calls next to the
  generated client).

## Constraints

- .NET 11, C# nullable on, warnings as errors. TypeScript strict.
- Docker must be running for the AppHost and the integration tests.
- The user runs every install, scaffold, codegen and git command; the plan lists them exactly.
- Choices are justified by what Gjum needs (see `CLAUDE.md`).

## Approaches considered

| | Approach | Trade-off | Outcome |
|---|---|---|---|
| A | Wire every layer once through one endpoint: Postgres via Aspire, health check that hits it, generated client, both test projects, CI | More setup now, but the first feature only contains the feature | **Picked** |
| B | API + app only; `/health` returns "ok", app uses plain `fetch`; add the rest with the first feature | Smallest start, but the evening log would mix plumbing with domain logic and be hard to review and debug | Rejected |
| — | Start Postgres with docker-compose instead of Aspire | Overlaps with Aspire, which `CLAUDE.md` already chose | Dropped |

## Design

### Layout

```
global.json                       pins the .NET 11 SDK (rollForward: latestFeature)
api/
  Gjum.slnx
  Directory.Build.props           net11.0, Nullable, ImplicitUsings, TreatWarningsAsErrors
  Directory.Packages.props        central package versions
  openapi/gjum.json               generated at build, committed
  src/
    Gjum.Domain/                  class library, no package or project references
    Gjum.Api/                     minimal API, Features/<Name>/
    Gjum.ServiceDefaults/         Aspire: OpenTelemetry, health check plumbing, resilience
    Gjum.AppHost/                 Aspire: starts Postgres + API
  tests/
    Gjum.Domain.Tests/            xUnit
    Gjum.Api.Tests/               xUnit + WebApplicationFactory + Testcontainers.PostgreSql
mobile/
  app/                            Expo Router screens
  src/api/                        generated types + one typed fetch client
.github/workflows/ci.yml
```

`global.json` sits at the repo root so CI and every workspace use the same SDK.

### API

- **Postgres connection:** the Aspire Npgsql client integration (`AddNpgsqlDataSource("gjum")`).
  It registers an `NpgsqlDataSource` and a health check for it. No EF Core yet.
- **`GET /health`** lives in `Features/Health/`. It runs `HealthCheckService.CheckHealthAsync()` and
  returns `HealthResponse { status, checks: [{ name, status }] }`, with 200 when healthy and 503
  otherwise. It never includes exception messages or connection details. It's a normal minimal-API
  endpoint (not `MapHealthChecks`), so it appears in the OpenAPI spec and the app gets a typed client
  for it. Splitting it into liveness and readiness probes is left to the deployment step.
- **OpenAPI:** the built-in `Microsoft.AspNetCore.OpenApi` package, with the document also written
  at build time to `api/openapi/gjum.json` (`Microsoft.Extensions.ApiDescription.Server`). The file is
  committed. It's the contract the mobile client is generated from.
- **CORS:** in Development only, allow the Expo web dev origin (`http://localhost:8081`).
- **Port:** HTTP on a fixed port, `5080`, so the app has a stable default URL. Local dev uses HTTP
  only, which avoids dev-certificate trust problems on simulators and phones later.

### AppHost

Starts a Postgres container (with a named data volume so data survives restarts) and a database
`gjum`, and starts the API with a reference to it. Expo isn't started by Aspire: its dev server is
interactive (keys to open the simulator, reload) and works better in its own terminal.

### Tests

- **`Gjum.Domain.Tests`:** one test that enforces the `CLAUDE.md` rule that `Domain` is dependency-free.
  It inspects the `Gjum.Domain` assembly's references and fails if any isn't part of .NET itself.
  This is a real guard, and the first place domain tests will live.
- **`Gjum.Api.Tests`:** `WebApplicationFactory` with a Postgres container from Testcontainers, with
  the connection string overridden in the factory. Two tests:
  1. With Postgres up: `GET /health` → 200, status `Healthy`.
  2. With an unreachable database (a connection string to a closed port, no container): `GET /health` → 503, status `Unhealthy`.
  Each test class owns its container. There's no shared state between classes.

### Mobile

- Expo with Expo Router and TypeScript strict. One screen that shows the API status, with loading,
  healthy, unhealthy and can't-reach-the-API states.
- **Client:** `openapi-typescript` generates types from `api/openapi/gjum.json` into
  `src/api/schema.d.ts`, and `openapi-fetch` makes typed calls with them. The screen uses TanStack Query
  (`useQuery`) for loading and error states. The generated file is committed.
- **API URL:** `EXPO_PUBLIC_API_URL`, defaulting to `http://localhost:5080`. Pointing a physical phone at
  the Mac later is only a change to this value.
- **Tests:** `jest-expo` + React Native Testing Library. One test per screen state, with the API client mocked.
- Scripts: `lint`, `typecheck` (`tsc --noEmit`), `test`, `generate:api`.

### CI (`.github/workflows/ci.yml`)

Runs on every push and pull request, with two parallel jobs on `ubuntu-latest`:

- **api:** setup-dotnet from `global.json`, restore, build (warnings as errors), test. Docker is already
  on the runner, so Testcontainers works. It then checks that `api/openapi/gjum.json` is unchanged after the build,
  so a forgotten spec update fails CI.
- **mobile:** setup-node 24, `npm ci`, `generate:api`, and fails if `schema.d.ts` changed. Then lint,
  typecheck, test.

## Calls I made (check these while reading)

1. A fixed API port `5080`, and HTTP only for local dev.
2. The health endpoint is a typed minimal-API endpoint, not `MapHealthChecks`, so it's in the OpenAPI spec.
3. Postgres is reached through Aspire's Npgsql integration. EF Core waits for the evening log.
4. The Domain test enforces "no dependencies" instead of testing a placeholder class.
5. Generated files (`gjum.json`, `schema.d.ts`) are committed, and CI fails if they drift from the code.
6. `openapi-typescript` + `openapi-fetch`, which only generate types plus one small client, over
   generators that also write TanStack Query hooks. There's less generated code to read, and the hooks stay ours.
7. Aspire doesn't start Expo.

## Left to the builder

- Exact package versions (latest stable at build time, pinned centrally).
- Aspire's resource names beyond `gjum`, and folder names inside `Features/Health/`.
- Styling of the status screen (plain is fine; the design system comes later).
