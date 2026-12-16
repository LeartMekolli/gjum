# Walking Skeleton Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Wire Gjum end to end once: Expo web app → generated TS client → `GET /health` → Postgres in Docker via Aspire, with tests for both halves and one CI pipeline.

**Architecture:** .NET 11 minimal API (vertical slice `Features/Health`) reaches Postgres through Aspire's Npgsql integration and reports it via a typed health endpoint. The API's OpenAPI document is written at build time and committed. The Expo app generates types from it. Aspire's AppHost starts Postgres and the API, and Expo runs in its own terminal.

**Tech Stack:** .NET 11, ASP.NET Core minimal APIs, Aspire (AppHost, ServiceDefaults, Npgsql), xUnit v3, Testcontainers.PostgreSql, Expo + Expo Router, TanStack Query, openapi-typescript + openapi-fetch, jest-expo + React Native Testing Library, GitHub Actions.

**Spec:** `docs/specs/2026-12-16-walking-skeleton-design.md`

## Global Constraints

- Agents change files only with Edit/Write. Every install, scaffold, codegen, `rm`, docker and git command is **run by the user**. Steps marked **(user)** show the exact command, and the agent stops until the user pastes the output.
- SDK pinned by root `global.json`: `11.0.101`, `rollForward: latestFeature`. Target `net11.0`.
- C#: `Nullable` enable, `ImplicitUsings` enable, `TreatWarningsAsErrors` true (all in `api/Directory.Build.props`).
- Package versions only in `api/Directory.Packages.props` (central package management). No `Version=` in any `.csproj`.
- `Gjum.Domain` has no package or project references.
- TypeScript `strict: true`.
- API HTTP port `5080`. Local dev is HTTP only. CORS allows `http://localhost:8081` in Development only.
- Aspire database resource name: `gjum` (it's also the connection string name `ConnectionStrings:gjum`).
- `/health` responses never contain exception messages or connection details.
- Committed generated files: `api/openapi/gjum.json`, `mobile/src/api/schema.d.ts`.
- No EF Core, auth, Hangfire, expo-sqlite, Drizzle or Azure in this plan.
- Commit messages: Conventional Commits, no AI attribution of any kind.

## Review Focus

1. **ServiceDefaults' own `/health`**: the Aspire template's `MapDefaultEndpoints()` maps `/health` in Development and would clash with ours. Expect a single `/health` (ours). Pinned by Task 3 re-running the API tests (WebApplicationFactory runs as Development).
2. **Build-time OpenAPI generation has no connection string**: the build runs the app's startup without Aspire, so `AddNpgsqlDataSource` would throw and break `dotnet build`. Expect the build to succeed and write `api/openapi/gjum.json`. Pinned by Task 2's build step and CI.
3. **Leaking failure details**: when Postgres is down, the health check's exception holds host and port. Expect the body to have only names and statuses. Pinned by `Unhealthy_body_has_no_failure_details` (Task 2).
4. **Browser CORS**: the web app on `:8081` calling `:5080` gets blocked and shows "can't reach" while the API is fine. Expect the `Access-Control-Allow-Origin: http://localhost:8081` header. Pinned by `Cors_allows_expo_web_origin` (Task 2).
5. **API not running**: the app must show an error state, not spin forever. Pinned by `shows_unreachable_when_request_fails` (Task 4).

---

### Before Task 1 (user): commit the docs

```sh
git add CLAUDE.md docs/specs docs/plans
git commit -m "docs: add walking skeleton design and plan, move to .NET 11"
```

---

### Task 1: API foundation and Domain guard

**Files:**
- Create: `global.json`, `api/Gjum.slnx`, `api/Directory.Build.props`, `api/Directory.Packages.props`
- Create: `api/src/Gjum.Domain/Gjum.Domain.csproj`
- Create: `api/tests/Gjum.Domain.Tests/Gjum.Domain.Tests.csproj`, `api/tests/Gjum.Domain.Tests/DomainDependencyTests.cs`

**Interfaces:**
- Produces: the solution, shared build props and central package file that every later .NET project uses.

- [ ] **Step 1 (user): scaffold.** From the repo root:

```sh
dotnet new globaljson --sdk-version 11.0.101 --roll-forward latestFeature
dotnet new install xunit.v3.templates
mkdir api && cd api
dotnet new sln -n Gjum
dotnet new buildprops
dotnet new packagesprops
dotnet new classlib -n Gjum.Domain -o src/Gjum.Domain
dotnet new xunit3 -n Gjum.Domain.Tests -o tests/Gjum.Domain.Tests
dotnet sln add src/Gjum.Domain tests/Gjum.Domain.Tests
rm src/Gjum.Domain/Class1.cs tests/Gjum.Domain.Tests/UnitTest1.cs
```

Expected: `api/Gjum.slnx` exists. If `dotnet new sln` wrote `Gjum.sln` instead, stop and report it.

- [ ] **Step 2: shared props.** `Directory.Build.props`: `TargetFramework` net11.0, `Nullable`, `ImplicitUsings`, `TreatWarningsAsErrors`. Remove the same properties from both `.csproj` files. Move every `PackageReference` version from the test `.csproj` into `Directory.Packages.props` as `PackageVersion` entries.

- [ ] **Step 3: write the failing test** in `DomainDependencyTests.cs`:

```csharp
[Fact]
public void Domain_references_only_dotnet_assemblies()
{
    var domain = Assembly.Load(new AssemblyName("Gjum.Domain"));
    var foreign = domain.GetReferencedAssemblies()
        .Select(a => a.Name!)
        .Where(n => n != "netstandard" && !n.StartsWith("System", StringComparison.Ordinal))
        .ToList();
    Assert.Empty(foreign);
}
```

- [ ] **Step 4: run it to verify it fails.** `dotnet test api/Gjum.slnx --filter Domain_references_only_dotnet_assemblies`. Expected: FAIL with `FileNotFoundException` for `Gjum.Domain` (no reference yet).

- [ ] **Step 5 (user):** `dotnet add api/tests/Gjum.Domain.Tests reference api/src/Gjum.Domain`

- [ ] **Step 6: run it to verify it passes.** Same command. Expected: PASS. Then `dotnet build api/Gjum.slnx` with 0 warnings.

- [ ] **Step 7 (user): commit.**

```sh
git add global.json api
git commit -m "chore(api): add solution, shared build props and Domain dependency guard"
```

---

### Task 2: Health endpoint, OpenAPI and integration tests

**Files:**
- Create: `api/src/Gjum.Api/` (from template), `api/src/Gjum.Api/Features/Health/HealthEndpoint.cs`, `api/src/Gjum.Api/Features/Health/HealthResponse.cs`
- Modify: `api/src/Gjum.Api/Program.cs`, `api/src/Gjum.Api/Properties/launchSettings.json`, `api/src/Gjum.Api/Gjum.Api.csproj`
- Create: `api/openapi/gjum.json` (generated by the build)
- Create: `api/tests/Gjum.Api.Tests/GjumApiFactory.cs`, `HealthyDatabaseTests.cs`, `UnreachableDatabaseTests.cs`

**Interfaces:**
- Produces: `GET /health` → `HealthResponse`. 200 when `Status == "Healthy"`, 503 otherwise.

```csharp
public sealed record HealthResponse(string Status, IReadOnlyList<HealthCheckEntry> Checks);
public sealed record HealthCheckEntry(string Name, string Status);
public static class HealthEndpoint { public static IEndpointRouteBuilder MapHealth(this IEndpointRouteBuilder app); }
public sealed class GjumApiFactory(string connectionString) : WebApplicationFactory<Program>;
```

- [ ] **Step 1 (user): scaffold and packages.** From `api/`:

```sh
dotnet new web -n Gjum.Api -o src/Gjum.Api
dotnet new xunit3 -n Gjum.Api.Tests -o tests/Gjum.Api.Tests
dotnet sln add src/Gjum.Api tests/Gjum.Api.Tests
dotnet add tests/Gjum.Api.Tests reference src/Gjum.Api
dotnet add src/Gjum.Api package Aspire.Npgsql
dotnet add src/Gjum.Api package Microsoft.AspNetCore.OpenApi
dotnet add src/Gjum.Api package Microsoft.Extensions.ApiDescription.Server
dotnet add tests/Gjum.Api.Tests package Microsoft.AspNetCore.Mvc.Testing
dotnet add tests/Gjum.Api.Tests package Testcontainers.PostgreSql
rm tests/Gjum.Api.Tests/UnitTest1.cs
```

Then the agent moves any `Version=` that landed in a `.csproj` into `Directory.Packages.props`, and removes properties already set by `Directory.Build.props`.

- [ ] **Step 2: write the failing tests.** `GjumApiFactory` sets the connection string with `builder.UseSetting("ConnectionStrings:gjum", connectionString)` (UseSetting, not ConfigureAppConfiguration, so it's visible while `Program` registers services).

`HealthyDatabaseTests` (owns a `PostgreSqlContainer`, started and disposed via xUnit's `IAsyncLifetime`):

```csharp
[Fact]
public async Task Health_is_healthy_when_database_reachable()
{
    var response = await _client.GetAsync("/health");
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var body = await response.Content.ReadFromJsonAsync<HealthResponse>();
    Assert.Equal("Healthy", body!.Status);
    Assert.NotEmpty(body.Checks);
}

[Fact]
public async Task Cors_allows_expo_web_origin()
{
    var request = new HttpRequestMessage(HttpMethod.Get, "/health");
    request.Headers.Add("Origin", "http://localhost:8081");
    var response = await _client.SendAsync(request);
    Assert.Equal("http://localhost:8081",
        response.Headers.GetValues("Access-Control-Allow-Origin").Single());
}
```

`UnreachableDatabaseTests` (no container). Its connection string is `Host=127.0.0.1;Port=1;Database=gjum;Username=gjum;Password=gjum`:

```csharp
[Fact]
public async Task Health_is_unhealthy_when_database_unreachable()
{
    var response = await _client.GetAsync("/health");
    Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    var body = await response.Content.ReadFromJsonAsync<HealthResponse>();
    Assert.Equal("Unhealthy", body!.Status);
}

[Fact]
public async Task Unhealthy_body_has_no_failure_details()
{
    var raw = await (await _client.GetAsync("/health")).Content.ReadAsStringAsync();
    Assert.DoesNotContain("127.0.0.1", raw);
    Assert.DoesNotContain("Port", raw);
    Assert.DoesNotContain("Exception", raw);
}
```

- [ ] **Step 3: run them to verify they fail.** With Docker running: `dotnet test api/Gjum.slnx --filter "FullyQualifiedName~Gjum.Api.Tests"`. Expected: FAIL (`/health` returns 404).

- [ ] **Step 4: implement.**
  - `Program.cs`: `AddOpenApi()`, `AddNpgsqlDataSource("gjum")` (it registers the Npgsql health check), a Development-only CORS policy for `http://localhost:8081`, `MapOpenApi()`, `MapHealth()`. Skip `AddNpgsqlDataSource` when `Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider"` (build-time document generation, which has no connection string. This is the pattern from Microsoft's "build-time OpenAPI document" docs). If `Program` isn't public in .NET 11's template, add `public partial class Program;`.
  - `MapHealth`: `HealthCheckService.CheckHealthAsync(ct)`, then map entries to `HealthCheckEntry(name, status.ToString())`. Return `TypedResults.Ok(...)` when healthy, else `TypedResults.Json(..., statusCode: 503)`. Declare both with `.Produces<HealthResponse>(200).Produces<HealthResponse>(503)`.
  - `launchSettings.json`: one `http` profile, `applicationUrl` `http://localhost:5080`.
  - `Gjum.Api.csproj`: `OpenApiDocumentsDirectory` = `$(MSBuildProjectDirectory)/../../openapi`, `OpenApiGenerateDocumentsOptions` = `--file-name gjum`.

- [ ] **Step 5: run them to verify they pass.** Same command. Expected: 4 PASS.

- [ ] **Step 6: verify the build writes the spec.** `dotnet build api/Gjum.slnx`. Expected: 0 warnings, and `api/openapi/gjum.json` exists and contains `"/health"` and a `HealthResponse` schema.

- [ ] **Step 7 (user): commit.**

```sh
git add api
git commit -m "feat(api): add health endpoint backed by Postgres check, with OpenAPI spec"
```

---

### Task 3: Aspire AppHost and ServiceDefaults

**Files:**
- Create: `api/src/Gjum.AppHost/` (from template, `AppHost.cs`), `api/src/Gjum.ServiceDefaults/` (from template, `Extensions.cs`)
- Modify: `api/src/Gjum.Api/Program.cs`, `api/src/Gjum.ServiceDefaults/Extensions.cs`

**Interfaces:**
- Consumes: `Gjum.Api` and connection name `gjum` (Task 2).
- Produces: `dotnet run --project api/src/Gjum.AppHost` starts everything.

- [ ] **Step 1 (user): scaffold.** From `api/`:

```sh
dotnet new install Aspire.ProjectTemplates
dotnet new aspire-apphost -n Gjum.AppHost -o src/Gjum.AppHost
dotnet new aspire-servicedefaults -n Gjum.ServiceDefaults -o src/Gjum.ServiceDefaults
dotnet sln add src/Gjum.AppHost src/Gjum.ServiceDefaults
dotnet add src/Gjum.AppHost reference src/Gjum.Api
dotnet add src/Gjum.Api reference src/Gjum.ServiceDefaults
dotnet add src/Gjum.AppHost package Aspire.Hosting.PostgreSQL
```

Then the agent centralises versions as in Task 2.

- [ ] **Step 2: AppHost.** `AddPostgres("postgres").WithDataVolume()`, `.AddDatabase("gjum")`, `AddProject<Projects.Gjum_Api>("api").WithReference(db).WaitFor(db)`.

- [ ] **Step 3: ServiceDefaults.** Delete `MapDefaultEndpoints` (and its `/health` and `/alive` mappings) from `Extensions.cs`, because Gjum owns `/health` (Review Focus 1). Keep OpenTelemetry, service discovery and resilience. In `Program.cs`, call `builder.AddServiceDefaults()`.

- [ ] **Step 4: run the API tests.** `dotnet test api/Gjum.slnx --filter "FullyQualifiedName~Gjum.Api.Tests"`. Expected: 4 PASS. `dotnet build api/Gjum.slnx` gives 0 warnings.

- [ ] **Step 5 (user): run it for real.** With Docker running: `dotnet run --project api/src/Gjum.AppHost`. Then in a second terminal, `curl -i http://localhost:5080/health`. Expected: the dashboard link prints, and curl gets `200` with `"status":"Healthy"`. Stop `postgres` in the dashboard and run curl again. Expected: `503`, `"status":"Unhealthy"`. Paste both outputs.

- [ ] **Step 6 (user): commit.**

```sh
git add api
git commit -m "feat(api): start Postgres and API together with Aspire"
```

---

### Task 4: Expo app showing API status

**Files:**
- Create: `mobile/` (from template), `mobile/src/api/schema.d.ts` (generated), `mobile/src/api/client.ts`
- Create: `mobile/src/features/health/fetchHealth.ts`, `HealthStatus.tsx`, `HealthStatus.test.tsx`
- Modify: `mobile/app/_layout.tsx`, `mobile/app/index.tsx`, `mobile/package.json`, `mobile/tsconfig.json`, `mobile/eslint.config.js`

**Interfaces:**
- Consumes: `api/openapi/gjum.json` (Task 2).
- Produces:

```ts
// src/api/client.ts
export const api: Client<paths>; // baseUrl: process.env.EXPO_PUBLIC_API_URL ?? "http://localhost:5080"
// src/features/health/fetchHealth.ts
export type HealthResponse = components["schemas"]["HealthResponse"];
export async function fetchHealth(): Promise<HealthResponse>; // 200 → data, 503 → error body; network failure → throws
// src/features/health/HealthStatus.tsx
export function HealthStatus(): JSX.Element;
```

- [ ] **Step 1 (user): scaffold and packages.** From the repo root:

```sh
npx create-expo-app@latest mobile
cd mobile
npm run reset-project        # answer "n" (delete the example code)
npx expo install @tanstack/react-query
npm install openapi-fetch
npm install -D openapi-typescript jest-expo jest @types/jest @testing-library/react-native
npx expo lint                # creates eslint.config.js
```

- [ ] **Step 2: config.** In `package.json`, add the scripts `"generate:api": "openapi-typescript ../api/openapi/gjum.json -o src/api/schema.d.ts"`, `"typecheck": "tsc --noEmit"`, `"test": "jest"`, `"lint": "expo lint"`, plus `"jest": { "preset": "jest-expo" }`. Check that `tsconfig.json` has `"strict": true`. Add `src/api/schema.d.ts` to the ESLint ignores.

- [ ] **Step 3 (user):** `cd mobile && npm run generate:api`. Expected: `src/api/schema.d.ts` is created.

- [ ] **Step 4: write the failing tests** in `HealthStatus.test.tsx`. Mock `./fetchHealth`, and render inside a fresh `QueryClient({ defaultOptions: { queries: { retry: false } } })`:

```tsx
test("shows checking while loading", ...);           // fetchHealth never resolves → "Checking the API…"
test("shows healthy when API and database are up", ...); // { status: "Healthy", checks: [] } → "API and database are up"
test("shows database down when API reports unhealthy", ...); // { status: "Unhealthy", checks: [] } → "API is up, but it can't reach the database"
test("shows unreachable when request fails", ...);   // rejects → "Can't reach the API"
```

- [ ] **Step 5: run them to verify they fail.** `cd mobile && npm test -- HealthStatus`. Expected: FAIL (module not found).

- [ ] **Step 6: implement.** `client.ts` and `fetchHealth.ts` as in Interfaces. `HealthStatus` uses `useQuery({ queryKey: ["health"], queryFn: fetchHealth })` and renders the four exact strings above. `_layout.tsx` wraps a `Stack` in `QueryClientProvider` (one module-level `QueryClient`). `index.tsx` renders `<HealthStatus />`.

- [ ] **Step 7: run them to verify they pass.** `npm test -- HealthStatus` gives 4 PASS. `npm run typecheck` and `npm run lint` are clean.

- [ ] **Step 8 (user): see it.** With the AppHost running: `cd mobile && npx expo start --web`. Expected: the page shows "API and database are up". Stop `postgres` in the Aspire dashboard and reload. Expected: "API is up, but it can't reach the database". Stop the AppHost and reload. Expected: "Can't reach the API".

- [ ] **Step 9 (user): commit.**

```sh
git add mobile
git commit -m "feat(mobile): add Expo app showing API status via generated client"
```

---

### Task 5: CI, README and test checklist

**Files:**
- Create: `.github/workflows/ci.yml`, `docs/testing/walking-skeleton.md`
- Modify: `README.md`

- [ ] **Step 1: `ci.yml`.** Triggers: `push`, `pull_request`. Two parallel jobs on `ubuntu-latest`:
  - `api`: checkout, `actions/setup-dotnet` with `global-json-file: global.json`, `dotnet restore api/Gjum.slnx`, `dotnet build api/Gjum.slnx --no-restore`, `dotnet test api/Gjum.slnx --no-build`, `git diff --exit-code api/openapi/gjum.json`.
  - `mobile` (`working-directory: mobile`): checkout, `actions/setup-node` node 24 with npm cache, `npm ci`, `npm run generate:api`, `git diff --exit-code src/api/schema.d.ts`, `npm run lint`, `npm run typecheck`, `npm test`.

- [ ] **Step 2: README.** Add a short "Run locally" section: what to install (.NET 11 SDK, Node 24, Docker Desktop), how to start the AppHost, how to start Expo web, and how to run both test suites.

- [ ] **Step 3: test checklist** `docs/testing/walking-skeleton.md` per `CLAUDE.md`, covering only what this plan adds: the three status states in the browser, the API not running, the AppHost restart keeping data, and CI passing. Devices: web only for now, and say that the simulator and phones come later.

- [ ] **Step 4: full suite.** `dotnet test api/Gjum.slnx` and `cd mobile && npm test && npm run lint && npm run typecheck`. Everything should be green.

- [ ] **Step 5 (user): commit, push, check CI.**

```sh
git add .github README.md docs/testing
git commit -m "ci: build and test api and mobile on every push"
git push -u origin HEAD
```

Expected: both CI jobs are green on GitHub.
