# Azure Deploy Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Every merge to `master` deploys the API to Azure Container Apps (Neon Postgres behind it) and the Expo web build to GitHub Pages, at no cost.

**Architecture:** `infra/main.bicep` describes a Container Apps environment and one Container App. CI publishes the API image to `ghcr.io` with the .NET SDK (no Dockerfile), applies the Bicep through an OIDC login, smoke-tests `/health`, then exports the Expo web build with the live API URL and publishes it to GitHub Pages. The API allows the Pages origin through configuration.

**Tech Stack:** Bicep, Azure Container Apps (Consumption), Neon Postgres, GitHub Actions (`azure/login`, `docker/login-action`, `actions/upload-pages-artifact`, `actions/deploy-pages`), .NET SDK container publishing, Expo static web export.

**Spec:** `docs/specs/2026-12-21-azure-deploy-design.md`

## Global Constraints

- Agents change files only with Edit/Write. Every install, `expo`, `az`, `git`, portal and GitHub settings action is **run by the user**. Steps marked **(user)** show what to run; the agent stops until the user reports the output.
- Never paste secrets into chat or files. They live only in GitHub environment secrets.
- Azure region: `germanywestcentral` (resource group `gjum`). Neon: AWS `eu-central-1`.
- Image: `ghcr.io/leartmekolli/gjum-api:<commit sha>` (lowercase, as ghcr requires).
- Web origin: `https://leartmekolli.github.io`. Web base path: `/gjum`.
- Container App: 0.25 vCPU, `0.5Gi`, min 0 / max 1 replicas, external ingress on port 8080, logs destination `none`.
- Config keys: connection string `ConnectionStrings:gjum` (env `ConnectionStrings__gjum`), CORS `Cors:AllowedOrigins` (env `Cors__AllowedOrigins__0`).
- GitHub environment `production` secrets: `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`, `NEON_CONNECTION_STRING`.
- No paid resource: no Azure Postgres, Container Registry, Log Analytics, Static Web Apps, Blob Storage, `azd`.
- Commit messages: Conventional Commits, no AI attribution of any kind.

## Review Focus

1. **A newer push cancels a running deploy.** The workflow-level `concurrency` has `cancel-in-progress: true`, which would kill `deploy-api` halfway through a Bicep apply. Expect cancellation only for pull requests. Pinned by Task 4 Step 1.
2. **CORS in production.** Today CORS runs only in Development, so the live page would show "Can't reach the API" while the API is fine. Expect the Pages origin allowed in Production, `localhost:8081` not. Pinned by `CorsTests` (Task 1).
3. **Base path breaks local dev.** `/gjum` must apply only to the Pages export, or `localhost:8081` serves a blank page. Pinned by Task 2 Steps 3–4.
4. **First deploy with a private image.** New ghcr packages start private, so the first Container App revision can't pull. Expect a documented failure, then success after making the package public. Pinned by Task 6.
5. **Cold start in the smoke test.** After idle, the first `/health` waits for a container start plus Neon waking. Expect one request with a long timeout, not a retry loop. Pinned by Task 4 Step 2.

---

### Before Task 1 (user): commit the docs

```sh
git add docs/specs/2026-12-21-azure-deploy-design.md docs/plans/2026-12-21-azure-deploy.md
git commit -m "docs: add Azure deploy design and plan"
```

---

### Task 1: CORS origins from configuration

**Files:**
- Modify: `api/src/Gjum.Api/Program.cs` (the `ExpoWebDev` policy and `UseCors` block)
- Modify: `api/tests/Gjum.Api.Tests/GjumApiFactory.cs`
- Create: `api/tests/Gjum.Api.Tests/CorsTests.cs`

**Interfaces:**
- Produces: the API reads allowed origins from `Cors:AllowedOrigins` (string array) in every environment, plus `http://localhost:8081` in Development. Task 3 sets `Cors__AllowedOrigins__0`.
- Produces: `GjumApiFactory(string connectionString, string environment = "Development", IReadOnlyDictionary<string, string>? settings = null)`.

- [ ] **Step 1: extend the factory.** Add the two optional parameters. Call `builder.UseEnvironment(environment)` and `builder.UseSetting(key, value)` for each setting, alongside the existing connection string. Existing tests keep compiling unchanged.

- [ ] **Step 2: write the failing tests** in `CorsTests.cs`. Use the same unreachable connection string as `UnreachableDatabaseTests` (CORS headers don't depend on the database; no container needed). One factory with `environment: "Production"` and `settings: { ["Cors:AllowedOrigins:0"] = "https://leartmekolli.github.io" }`. Each test sends `GET /health` with an `Origin` header:

```csharp
[Fact] Configured_origin_is_allowed_in_production()
    // Origin https://leartmekolli.github.io → Access-Control-Allow-Origin == "https://leartmekolli.github.io"
[Fact] Unknown_origin_is_not_allowed()
    // Origin https://evil.example → no Access-Control-Allow-Origin header
[Fact] Expo_dev_origin_is_not_allowed_in_production()
    // Origin http://localhost:8081 → no Access-Control-Allow-Origin header
```

- [ ] **Step 3: run them.** `dotnet test --solution api/Gjum.slnx --filter "FullyQualifiedName~CorsTests"`. Expected: `Configured_origin_is_allowed_in_production` fails (no CORS outside Development); the other two pass.

- [ ] **Step 4: implement.** In `Program.cs`, read `Cors:AllowedOrigins` as `string[]` (empty if missing), append `http://localhost:8081` in Development, register them as the **default** CORS policy, and call `app.UseCors()` unconditionally. Remove the `ExpoWebDev` name and the Development-only `if`. Update the comment: origins come from config so the deployed web build can call the API.

- [ ] **Step 5: run the API tests.** `dotnet test --solution api/Gjum.slnx --filter "FullyQualifiedName~Gjum.Api.Tests"`. Expected: all pass, including the existing `Cors_allows_expo_web_origin`. `api/openapi/gjum.json` unchanged (`git diff --stat api/openapi`).

- [ ] **Step 6 (user): commit.**

```sh
git add api/src/Gjum.Api/Program.cs api/tests/Gjum.Api.Tests
git commit -m "feat(api): read allowed CORS origins from configuration"
```

---

### Task 2: Static web export under a base path

**Files:**
- Modify: `mobile/app.json` (`web.output`)
- Create: `mobile/app.config.ts`

**Interfaces:**
- Produces: `EXPO_BASE_URL` env var. Unset → app served from `/` (local dev unchanged). `/gjum` → export for Pages. Task 4 sets it, together with `EXPO_PUBLIC_API_URL`.

- [ ] **Step 1: static output.** `app.json`: `"output": "server"` → `"static"`.

- [ ] **Step 2: base URL from env.** `app.config.ts` takes the `app.json` config (`ConfigContext` from `expo/config`) and returns it with `experiments.baseUrl` set to `process.env.EXPO_BASE_URL` when that's set, keeping the other `experiments` keys. Comment: GitHub Pages serves the repo under `/gjum`; locally the app stays at `/`.

- [ ] **Step 3: checks.** `cd mobile && npm run lint && npm run typecheck && npm test`. Expected: all pass.

- [ ] **Step 4 (user): try both exports.** From `mobile/`:

```sh
npx expo start --web            # page at http://localhost:8081 still says "API and database are up" (AppHost running)
EXPO_BASE_URL=/gjum npx expo export --platform web
grep -o '/gjum/_expo/[^"]*\.js' dist/index.html | head -1
```

Expected: the dev page works at `/`; the `grep` prints one script path starting with `/gjum/_expo/`. (`dist/` is gitignored.)

- [ ] **Step 5 (user): commit.**

```sh
git add mobile/app.json mobile/app.config.ts
git commit -m "feat(mobile): export the web build as static files with a configurable base path"
```

---

### Task 3: Bicep for the Container App

**Files:**
- Create: `infra/main.bicep`
- Modify: `.github/workflows/ci.yml` (new `infra` job)

**Interfaces:**
- Produces: `main.bicep` parameters `image` (string), `neonConnectionString` (`@secure()` string), `webOrigin` (string); output `apiUrl` (string, `https://<ingress fqdn>`). Location from `resourceGroup().location`. Task 4 calls it.

- [ ] **Step 1: write `main.bicep`.** Latest stable `Microsoft.App` API version that supports logs destination `none`. Resource names `gjum-env` and `gjum-api`.
  - `Microsoft.App/managedEnvironments`: `appLogsConfiguration: { destination: 'none' }`, Consumption only (no workload profiles).
  - `Microsoft.App/containerApps`:
    - `configuration.ingress`: `external: true`, `targetPort: 8080`, `allowInsecure: false`
    - `configuration.secrets`: `db-connection` = `neonConnectionString`
    - container `api`: `image`, `cpu: json('0.25')`, `memory: '0.5Gi'`, env `ConnectionStrings__gjum` (secretRef `db-connection`), `Cors__AllowedOrigins__0` = `webOrigin`
    - `scale`: `minReplicas: 0`, `maxReplicas: 1`
  - A comment at the top: why there's no Log Analytics, registry or database here (the spec's cost constraints, one line each).

- [ ] **Step 2: validate in CI.** New job `infra` in `ci.yml` (runs on push and PR like the others): checkout, then `az bicep build --file infra/main.bicep --stdout > /dev/null`. `ubuntu-latest` has the Azure CLI; no login needed.

- [ ] **Step 3 (user): validate locally if the Azure CLI is installed** (optional; CI does it anyway):

```sh
az bicep build --file infra/main.bicep --stdout > /dev/null && echo OK
```

Expected: `OK`, no warnings.

- [ ] **Step 4 (user): commit.**

```sh
git add infra/main.bicep .github/workflows/ci.yml
git commit -m "feat(infra): describe the API's Container App in Bicep"
```

---

### Task 4: Deploy jobs

**Files:**
- Modify: `.github/workflows/ci.yml`

**Interfaces:**
- Consumes: `main.bicep` (Task 3), `EXPO_BASE_URL` (Task 2), the `production` secrets (Global Constraints).
- Produces: job `deploy-api` with output `api-url`; job `deploy-web`.

- [ ] **Step 1: concurrency.** Workflow level: keep `group: ci-${{ github.ref }}`, change to `cancel-in-progress: ${{ github.event_name == 'pull_request' }}`, with a comment: a push to `master` may be deploying and must never be cut off.

- [ ] **Step 2: `deploy-api`.** `needs: [api, mobile, infra]`, `if: github.event_name == 'push' && github.ref == 'refs/heads/master'`, `environment: production`, permissions `contents: read`, `packages: write`, `id-token: write`, job-level `concurrency: { group: deploy-production, cancel-in-progress: false }`. Steps:
  1. checkout, `actions/setup-dotnet` (`global-json-file: global.json`)
  2. `docker/login-action` to `ghcr.io` with `github.actor` / `secrets.GITHUB_TOKEN`
  3. `dotnet publish api/src/Gjum.Api -c Release -t:PublishContainer -p:ContainerRegistry=ghcr.io -p:ContainerRepository=leartmekolli/gjum-api -p:ContainerImageTag=${{ github.sha }}`
  4. `azure/login` with `client-id`, `tenant-id`, `subscription-id` from the secrets
  5. `az deployment group create --resource-group gjum --template-file infra/main.bicep --parameters image=… webOrigin=https://leartmekolli.github.io neonConnectionString="$NEON_CONNECTION_STRING" --query properties.outputs.apiUrl.value -o tsv`, the secret passed through `env:`; write the URL to `$GITHUB_OUTPUT` as `api-url`
  6. Smoke test: `curl --fail --silent --show-error --max-time 120 "$API_URL/health"`. Comment: a single request; after idle it waits for the container to start and Neon to wake, which takes tens of seconds, hence the long timeout.

- [ ] **Step 3: `deploy-web`.** `needs: deploy-api`, same `if`, `environment: { name: github-pages, url: ${{ steps.deploy.outputs.page_url }} }`, permissions `contents: read`, `pages: write`, `id-token: write`, same job-level concurrency group. Steps:
  1. checkout, `actions/setup-node` (as in `mobile`), `npm ci` in `mobile/`
  2. `npx expo export --platform web` in `mobile/` with env `EXPO_BASE_URL=/gjum`, `EXPO_PUBLIC_API_URL=${{ needs.deploy-api.outputs.api-url }}`
  3. `actions/upload-pages-artifact` with `path: mobile/dist`
  4. `actions/deploy-pages` (id `deploy`). Comment: artifact deploys skip Jekyll, so Expo's `_expo/` folder is served.

- [ ] **Step 4: check the workflow parses.** Read it back once for indentation; GitHub reports YAML errors on push. Expected: on a PR, `api`, `mobile`, `infra` run; `deploy-api` and `deploy-web` show as skipped.

- [ ] **Step 5 (user): commit.**

```sh
git add .github/workflows/ci.yml
git commit -m "ci: deploy the API to Azure and the web build to GitHub Pages from master"
```

---

### Task 5: Test checklist and README

**Files:**
- Create: `docs/testing/azure-deploy.md`
- Modify: `README.md` (live demo link at the top; a short "Deploy" section: merges to `master` deploy, where the infra lives, rollback = re-run an older run's deploy jobs)

- [ ] **Step 1: checklist** per `CLAUDE.md`, covering only what this plan adds:
  - Features: live page healthy; cold start after 10+ idle minutes (first load slower, then healthy); a merge deploys by itself; a failing test blocks the deploy; rollback by re-running an older run.
  - States: loading on the live page; Neon project suspended by hand in its console → page shows the database-down message, then recovers.
  - Security: `curl -H "Origin: https://evil.example" -i <apiUrl>/health` has no `Access-Control-Allow-Origin`; the repo has no connection string (`git grep -i "Password="` finds only test values).
  - Cost: Azure for Students credit still $100 a few days later; Container App shows 0 replicas when idle.
  - Devices: web on desktop Chrome and Safari, and the live URL in a phone browser (small and large). Native apps come later.

- [ ] **Step 2: run the full suite** (end of feature): `dotnet test --solution api/Gjum.slnx` and `cd mobile && npm run lint && npm run typecheck && npm test`. Expected: all pass.

- [ ] **Step 3 (user): commit.**

```sh
git add docs/testing/azure-deploy.md README.md
git commit -m "docs: add Azure deploy test checklist and live demo link"
```

---

### Task 6 (user): one-time setup and first deploy

Done once, in the browser. The agent waits for each result.

- [ ] **Step 1: setup** from the spec's "One-time setup" items 1–6 (Neon, provider `Microsoft.App`, resource group `gjum` in `germanywestcentral`, app registration with federated credential for `repo:LeartMekolli/gjum:environment:production` and Contributor on `gjum` only, `production` environment and secrets, Pages source "GitHub Actions", $1 budget alert).

- [ ] **Step 2: open the PR** (commands from the `commit-and-pr` skill). Expected: `api`, `mobile`, `infra` green; deploy jobs skipped.

- [ ] **Step 3: merge.** Expected: `deploy-api` publishes the image, then fails at the Bicep step because the image is private.

- [ ] **Step 4: make the image public.** GitHub → your profile → **Packages** → `gjum-api` → **Package settings** → **Change visibility** → Public.

- [ ] **Step 5: re-run failed jobs** on that workflow run. Expected: `deploy-api` green and the smoke test prints `"status":"Healthy"`; `deploy-web` green with the URL `https://leartmekolli.github.io/gjum/`.

- [ ] **Step 6: open the URL.** Expected: "API and database are up". Then go through `docs/testing/azure-deploy.md`.
