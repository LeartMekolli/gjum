# Test checklist: walking skeleton

Covers only what the skeleton adds: the API's health check, Aspire, the status screen and CI.
There are no user features yet, so the offline, night-across-midnight, time zone and two-device cases start with the evening log.

**Setup:** Docker Desktop running. Terminal 1, from the repo root: `dotnet run --project api/src/Gjum.AppHost`. Terminal 2: `cd mobile && npx expo start --web`.

## Features

- [ ] **Backend starts with one command.** Run the AppHost. Expected: the terminal prints a dashboard link; on its Resources page, `postgres`, `gjum` and `api` all show Running.
- [ ] **Healthy.** `curl -i http://localhost:5080/health`. Expected: `200 OK`, body `{"status":"Healthy","checks":[{"name":"PostgreSql","status":"Healthy"}]}`.
- [ ] **Database down.** Stop `postgres` in the dashboard, run the curl again. Expected: `503 Service Unavailable`, `"status":"Unhealthy"`, and no host names, ports or error text in the body.
- [ ] **Recovers by itself.** Start `postgres` again, wait until it's Running, run the curl again. Expected: `200` and `Healthy`, without restarting the API.
- [ ] **Data survives a restart.** Stop the AppHost (Ctrl+C) and start it again. Expected: `postgres` comes back Running and `/health` is `Healthy` (it reuses the same Docker volume, no fresh setup).

## States (web app)

- [ ] **Loading.** Reload the page. Expected: "Checking the API…" shows briefly, then a result.
- [ ] **Healthy.** Everything running. Expected: "API and database are up".
- [ ] **Database down.** Stop `postgres` in the dashboard, reload. Expected: "API is up, but it can't reach the database".
- [ ] **API not running.** Stop the AppHost, reload. Expected: "Can't reach the API", not an endless "Checking…".
- [ ] **Back up.** Start the AppHost again, reload. Expected: "API and database are up".

## Devices

- [ ] **Web** (Chrome or Safari): all states above.
- The iOS simulator, a small and a large phone, and Android come later. The app needs a reachable API address for phones, which is a later step.

## CI

- [ ] **Green on the PR.** Expected: both the `api` and `mobile` jobs pass.
- [ ] **Catches a stale spec.** Optional: change the `HealthResponse` record locally without running `npm run generate:api`, push to a scratch branch. Expected: `mobile` fails at "Generated API types are up to date". Delete the branch afterwards.
