# Azure deploy: design

Date: 2026-12-21
Status: approved 2026-12-21 (web hosting changed to GitHub Pages the same day, see "Approaches")

## Intent

The walking skeleton runs only on a laptop. We want it live: a public web address where the Expo web
build calls the deployed API, and the API checks a real Postgres database. Every merge to `master`
ships by itself from CI.

Doing this while the app is one endpoint means deploy problems (ports, CORS, secrets, cold starts)
show up alone, not tangled with the evening log. After this, every feature ships to a live URL.

```
GitHub Actions (push to master, after api + mobile jobs pass)
  deploy-api job
  │ 1 build API image ─────────────▶ ghcr.io/leartmekolli/gjum-api:<sha>  (public)
  │ 2 az deployment (Bicep) ───────▶ Azure resource group "gjum" (Germany West Central)
  │                                     ├─ Container Apps environment (logs off)
  │                                     └─ Container App "api" ◀── pulls image
  │                                           └─ secret: Neon connection string
  │ 3 smoke test GET /health
  deploy-web job
  │ 4 expo export (EXPO_PUBLIC_API_URL = api URL) ─▶ GitHub Pages
  ▼
Browser ──▶ leartmekolli.github.io/gjum ──fetch──▶ Container App /health ──▶ Neon Postgres (Frankfurt)
```

## Goals

- A public URL that shows the same status screen as locally, with "API and database are up".
- A merge to `master` deploys API and web with no manual step. A failed test means no deploy.
- The whole Azure setup is described in `infra/main.bicep` and reviewed in PRs like code.
- It costs nothing, and cannot cost anything.

## Non-goals

- Custom domain, staging environment, preview deploys per PR.
- Phone builds (EAS) pointing at the deployed API. That comes with phone testing.
- Telemetry export to Azure (Application Insights). The API already exports nothing without
  `OTEL_EXPORTER_OTLP_ENDPOINT`; production stays that way until we need it.
- Migrations in the pipeline. There are no tables yet; the evening log brings them.

## Anti-goals

- Anything that can bill money. No resource whose free allowance we could silently pass.
- Secrets in the repo or in Bicep files. No Azure password stored in GitHub.
- Changes made by hand in the portal that the repo doesn't know about (beyond the one-time setup below).
- Two deploy paths (`azd` next to the Bicep, or portal deploys next to CI).

## Constraints

- **Azure for Students** subscription: $100 credit, expires 2027-12-21, hard cap (resources stop when
  credit is gone; never billed).
- The subscription's "Allowed resource deployment regions" policy allows only `germanywestcentral`,
  `belgiumcentral`, `denmarkeast`, `austriaeast`, `indiasouthcentral`. We don't edit that policy:
  it belongs to the student offer.
- Only always-free plans:
  - Container Apps Consumption: 180,000 vCPU-s, 360,000 GiB-s, 2M requests per month per subscription.
  - Neon Free: 1 GB per project, 100 CU-hours per month, scales to zero after 5 idle minutes,
    never billed (writes fail past the limit).
  - GitHub Container Registry and GitHub Pages: free for a public repo.
- Not used because they cost money: Azure Database for PostgreSQL, Azure Container Registry,
  Log Analytics, Blob Storage static websites, and so `azd` / Aspire's Azure publishing, which create
  a registry and Log Analytics.
- The repo is public, so its image on `ghcr.io` can be public and needs no pull credentials.
- The user runs every Azure, Neon and GitHub setting change and every `git` command (`CLAUDE.md`).

## Approaches considered

How the Azure setup is defined:

| | Approach | Trade-off | Outcome |
|---|---|---|---|
| A | `infra/main.bicep` in the repo, applied by CI on every merge | One new language (~60 lines); every infra change is a reviewed diff, the setup can be rebuilt with one command, and there's one source of truth | **Picked** |
| B | One-time `az` CLI script, CI only swaps the image | Quicker start; later portal changes drift from the repo unseen | Rejected |
| C | Portal clicks plus written steps | Nothing to learn; not reviewable or repeatable | Rejected |
| — | Terraform | Needs its own state storage; nothing it adds for one Azure app | Dropped |
| — | Aspire `azd` deploy | Creates paid Container Registry and Log Analytics | Dropped |

Where the web build is hosted:

| | Option | Trade-off | Outcome |
|---|---|---|---|
| A | GitHub Pages | Always free, static, loads instantly while the API sleeps; outside Azure and served under `/gjum`, so Expo needs a base URL | **Picked** |
| B | The API container also serves the web files | No CORS, one deploy; the page waits for the container's cold start, and the web build lives inside the API image | Rejected |
| C | Azure Blob Storage static website | Stays in Azure; billed in cents, breaks "cannot cost anything" | Rejected |
| — | Azure Static Web Apps Free | The first pick, but its Free plan exists only in regions the student policy blocks | Impossible |

Hosting choices made earlier: Neon instead of Azure Postgres (always free vs ~$13+/month after 12
months), `ghcr.io` instead of Azure Container Registry (~$5/month), Azure for Students instead of
pay-as-you-go (hard cap vs alerts only).

## Design

### Azure resources (`infra/main.bicep`, resource group scope)

- Location: the resource group's location, `germanywestcentral`. Neon project in AWS `eu-central-1`
  (Frankfurt), the nearest Neon region.
- **Container Apps environment**, Consumption only, no `appLogsConfiguration` at all (Azure rejects
  the string `'none'`; leaving the setting out means no log destination). No Log Analytics; the live
  log stream in the portal still works.
- **Container App `api`**
  - Image `ghcr.io/leartmekolli/gjum-api:<sha>`, passed as a parameter.
  - External HTTPS ingress, target port 8080 (the .NET container default).
  - 0.25 vCPU, 0.5 GiB, min 0 / max 1 replicas. Scale to zero keeps idle cost at zero; max 1 caps
    the worst case well inside the free grant.
  - Secret `db-connection` from the secure parameter `neonConnectionString`, exposed as env
    `ConnectionStrings__gjum`, which the API already reads.
  - Env `Cors__AllowedOrigins__0 = https://leartmekolli.github.io`, from a parameter `webOrigin`.
    (A browser origin has no path, so `/gjum` isn't part of it.)
- **Output:** `apiUrl`.

### API changes

- CORS: keep the dev policy for `localhost:8081`; in every environment, also allow the origins in
  `Cors:AllowedOrigins` (empty locally, so nothing changes in dev).
- Container image built with the .NET SDK (`dotnet publish /t:PublishContainer`), no Dockerfile.
  Repository and tag passed on the command line in CI.
- `/health` and the OpenAPI document stay public as they are now.

### Mobile changes

- `app.json` `web.output`: `"server"` → `"static"`. The app has no server routes, and a static export
  is what GitHub Pages serves.
- Base URL `/gjum` for the GitHub Pages export (Expo Router's `experiments.baseUrl`). It must not
  break the local dev server at `localhost:8081`; if Expo applies it in dev too, set it only for the
  CI export.
- `EXPO_PUBLIC_API_URL` set by CI at export time from the Bicep output. Nothing changes locally.

### CI (`.github/workflows/ci.yml`)

Two new jobs in the existing pipeline. Both run only on `push` to `master`. GitHub allows one
environment per job, so API and web are separate jobs.

**`deploy-api`**, `needs: [api, mobile]`, `environment: production`,
permissions `id-token: write`, `packages: write`, `contents: read`:

1. Log in to `ghcr.io` with `GITHUB_TOKEN`, publish the API image tagged with the commit SHA.
2. `azure/login` with OIDC (no stored password).
3. `az deployment group create` with `main.bicep`, the image, and the Neon connection string from
   the `NEON_CONNECTION_STRING` secret; expose `apiUrl` as a job output.
4. Smoke test: `GET <apiUrl>/health` must return 200. The first call may wait for a cold start
   (container plus Neon waking), so this step allows up to 2 minutes, with a comment saying why.

**`deploy-web`**, `needs: deploy-api`, `environment: github-pages`,
permissions `pages: write`, `id-token: write`, `contents: read`:

1. `npx expo export --platform web` with `EXPO_PUBLIC_API_URL` from `deploy-api`'s output.
2. `actions/upload-pages-artifact` with `mobile/dist`, then `actions/deploy-pages`.

Both deploy jobs share the concurrency group `deploy-production` with `cancel-in-progress: false`:
a newer merge waits; it never cuts off a half-applied Bicep deploy.

Rollback: re-run the deploy jobs of an earlier green commit.

### One-time setup (the user, exact steps go in the plan)

1. Neon: sign up (no card), create project `gjum` in AWS Frankfurt, take the direct (unpooled)
   connection string and rewrite it in Npgsql form with `SSL Mode=Require`.
2. Azure: register the `Microsoft.App` provider; create resource group `gjum` in
   `germanywestcentral`.
3. Azure: app registration `gjum-github-deploy` with a federated credential for
   `repo:LeartMekolli/gjum:environment:production`; give it **Contributor on the resource group only**.
4. GitHub: environment `production` (deployments from `master` only) with secrets `AZURE_CLIENT_ID`,
   `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`, `NEON_CONNECTION_STRING`.
5. GitHub: Settings → Pages → Source: **GitHub Actions**.
6. Azure: a budget alert at $1 on the subscription if the student offer allows budgets, so any
   unexpected spend is noticed long before the credit is.
7. After the first image push: make the `gjum-api` package on `ghcr.io` public (new packages start
   private), then re-run the deploy.

### Tests

- No new unit tests: no new domain logic. The CORS change gets an API integration test: a
  configured origin gets the CORS header, an unknown one doesn't.
- The smoke test in CI checks every API deploy.
- Hand checklist in `docs/testing/azure-deploy.md`.

## Left to the builder

- Exact Bicep API versions, resource names beyond those above, and the file layout inside `infra/`.
- Whether to validate the Bicep in the PR jobs (`az bicep build`) as well; recommended, it's free.
