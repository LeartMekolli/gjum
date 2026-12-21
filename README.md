# Gjum

Sleep and stress tracker: an evening log plus a morning check-in, and the app finds what's costing you sleep. "Gjumi" is Albanian for "sleep".

**Live demo:** https://leartmekolli.github.io/gjum/ (the first load after a quiet spell takes a few seconds while the API wakes up)

- `api/`: .NET 11 backend (ASP.NET Core, PostgreSQL, .NET Aspire)
- `mobile/`: Expo (React Native) app
- `infra/`: Azure resources in Bicep

## Run locally

### Install

- [.NET 11 SDK](https://dotnet.microsoft.com/download)
- [Node.js 24](https://nodejs.org)
- [Docker Desktop](https://www.docker.com/products/docker-desktop), running. Aspire and the API integration tests start Postgres in it.

Then install the app's packages once:

```sh
cd mobile && npm install
```

### Start

Backend (Postgres and the API), from the repo root:

```sh
dotnet run --project api/src/Gjum.AppHost
```

The terminal prints the Aspire dashboard link. The API listens on `http://localhost:5080`.

App, in a second terminal:

```sh
cd mobile && npx expo start --web
```

The page should say "API and database are up".

### Test

```sh
dotnet test --solution api/Gjum.slnx                 # API and Domain tests (needs Docker)
cd mobile && npm test && npm run lint && npm run typecheck
```

### After changing an API endpoint

The build rewrites `api/openapi/gjum.json`. Regenerate the app's types from it and commit both files:

```sh
cd mobile && npm run generate:api
```

CI fails if either file is out of date.

## Deploy

Every merge to `master` deploys by itself once CI's checks pass (`.github/workflows/ci.yml`):

- **API:** image pushed to `ghcr.io/leartmekolli/gjum-api`, then `infra/main.bicep` updates the Container App in Azure (resource group `gjum`, Germany West Central). The database is Neon's free Postgres.
- **Web:** the Expo web build is published to GitHub Pages.

Everything runs on free plans; see `docs/specs/2026-12-21-azure-deploy-design.md` for why each one.

**Roll back:** open an earlier green run of the CI workflow on `master` and re-run its `deploy-api` and `deploy-web` jobs.
