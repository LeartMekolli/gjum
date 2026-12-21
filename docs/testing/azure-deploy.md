# Test checklist: Azure deploy

Covers only what the deploy adds: the live web build, the API on Azure, Neon, CORS and the CI deploy.
There are still no user features, so offline, night-across-midnight, time zone and two-device cases
start with the evening log.

**Setup:** the first deploy has gone through (plan Task 6). You need two addresses:
- Web: `https://leartmekolli.github.io/gjum/`
- API: the `deploy-api` job's **Apply Bicep** step output, or Azure portal → `gjum-api` → **Application Url**. Below it's `<api>`.

## Features

- [ ] **Live page is healthy.** Open the web address. Expected: "API and database are up".
- [ ] **Cold start.** Leave it alone for 15+ minutes, then reload. Expected: "Checking the API…" for a few seconds (the container and Neon wake up), then "API and database are up". Not "Can't reach the API".
- [ ] **A merge deploys by itself.** Merge any small PR to `master`. Expected: in **Actions**, `deploy-api` then `deploy-web` run and go green, no manual step.
- [ ] **A failing check blocks the deploy.** Optional: on a scratch branch, break a test and open a PR. Expected: deploy jobs show as skipped on the PR. (They never run on PRs; on `master` they need `api`, `mobile` and `infra` green.) Close the PR and delete the branch.
- [ ] **Roll back.** Open an older green CI run on `master` → **Re-run jobs** for `deploy-api` and `deploy-web`. Expected: both go green; the page still works. Re-run the newest run afterwards to go back.

## States (live web page)

- [ ] **Loading.** Reload. Expected: "Checking the API…" briefly, then a result.
- [ ] **Database down.** In the Neon console, open the project → **Settings** → suspend the compute (or block it with **IP Allow**: only your own IP), then reload. Expected: "API is up, but it can't reach the database". Undo it, reload. Expected: "API and database are up", without redeploying.
- [ ] **API down.** Azure portal → `gjum-api` → **Stop**, reload. Expected: "Can't reach the API", not an endless "Checking…". **Start** it again, reload. Expected: healthy.

## Security

- [ ] **Other sites can't call the API.** `curl -i -H "Origin: https://evil.example" <api>/health`. Expected: `200`, and **no** `access-control-allow-origin` header.
- [ ] **The live site can.** `curl -i -H "Origin: https://leartmekolli.github.io" <api>/health`. Expected: `access-control-allow-origin: https://leartmekolli.github.io`.
- [ ] **No secrets in the repo.** `git grep -n "Password="`. Expected: only the fake test values in `api/tests/`.
- [ ] **No secrets in logs.** Open the latest `deploy-api` run → **Apply Bicep**. Expected: the connection string shows as `***`.

## Cost

- [ ] **Still free.** Azure portal → **Education** → **Overview**, a few days after the first deploy. Expected: credit still $100, December costs $0.00.
- [ ] **Scales to zero.** Azure portal → `gjum-api` → **Revisions and replicas**, after 15 idle minutes. Expected: 0 running replicas.

## Devices

- [ ] **Desktop:** Chrome and Safari, all of Features and States above.
- [ ] **Small phone** (iPhone SE size, or Chrome DevTools device mode): the live page fits, text isn't cut off.
- [ ] **Large phone / Android** browser: same.
- The installed iOS and Android apps come later; they don't use this deploy yet.
