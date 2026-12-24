# Staging Reset (from-scratch redeploy)

When staging gets into a state that's faster to nuke than to fix — stuck Postgres RP, zombie resources from a topology change, surprise mis-configurations — this runbook walks through wiping `rg-yumney-staging` and letting `aspire deploy` recreate it from scratch.

Allow ~30 min end-to-end: RG delete (15 min, CAE long-pole) + deploy run (12 min) + post-deploy fixups.

## When to use this

Reach for it when targeted fixes have failed. Typical triggers:

- Postgres Flexible Server stuck in a non-`Ready` state that `restart` can't recover (see `feedback_aspire_deploy_no_gc` / ADR notes on stuck RP state).
- Accumulated zombies from `aspire deploy`'s no-GC behaviour after the AppHost topology shrinks (orphaned identities, retired Container Apps).
- Key Vault, Container App secrets, or storage accounts that have drifted from what the AppHost expects.

Don't use it for routine code changes. The bypass cost (downtime + reset of any data in staging DBs) only pays off when surgical repair is genuinely harder than redeploy.

## Pre-flight checks

```bash
az login --use-device-code              # if your CLI session is stale
gh auth status                          # need a token that can push to develop
az group show -n rg-yumney-staging -o table
```

Confirm with a teammate before proceeding — staging being down for 30 min surprises the e2e suite and anyone clicking through the deployed app.

## Step 1 — delete the resource group

```bash
az group delete -n rg-yumney-staging --yes --no-wait
```

Poll until gone (CAE is the long-pole; everything else falls in 1–2 min):

```bash
until [ "$(az group exists -n rg-yumney-staging)" = "false" ]; do sleep 30; done
```

## Step 2 — purge soft-deleted Key Vault

Aspire generates a **deterministic** resource-name suffix (e.g. `s4o3y2r2yamcs`) based on the subscription + RG, so the next `aspire deploy` will try to create `postgreskv-<same-suffix>` again. Without a purge, the freshly-deleted vault sits in 90-day soft-delete and the new create collides.

```bash
az keyvault list-deleted --query "[?starts_with(name,'postgreskv')]" -o table
az keyvault purge --name postgreskv-<suffix> --location northeurope
```

## Step 3 — URLs and Keycloak clients (automated)

Nothing to do by hand. The Container Apps Environment gets a fresh random domain on each create, and the Deploy workflow handles it:

- `Resolve environment URLs` reads the gateway and Keycloak FQDNs from Azure. The repo vars `GATEWAY_URL` / `KEYCLOAK_URL` are only a fallback for a resource group that does not exist yet.
- `Deploy to Azure` compares the URLs after `aspire deploy` with the ones it shipped. On a new environment they differ, so it rewrites the frontend `app-config.json` and the realm JSON and runs `aspire deploy` a second time.
- Keycloak's `KC_DB_URL_HOST` comes from the Postgres Flexible Server's Bicep output; there is no `POSTGRES_HOST` var any more.
- `Align Keycloak clients with this environment` sets the `yumney-web` redirect URIs to the gateway, turns off its password grant (only the test suites use it) and sets the `yumney-api` secret to `secrets.YUMNEY_API_CLIENT_SECRET` on every deploy, then checks a `client_credentials` grant.

## Step 4 — trigger the deploy

Start the Deploy workflow by hand on `develop`:

```bash
gh workflow run deploy.yml --ref develop
```

Watch with `gh run watch <id>`. Run details: [`.github/workflows/deploy.yml`](../../.github/workflows/deploy.yml). Notable steps:

- `Diagnose Postgres health` — has an `az group exists` guard so it skips cleanly on a fresh RG.
- `Deploy to Azure` — `aspire deploy`, ~5 min.
- `Seed Keycloak realm to file share` — uploads `Realms/yumney-realm.json` into the `bm0` Azure File volume, restarts Keycloak so `--import-realm` runs. Without this, only the `master` realm initializes.
- `Run EF migrations` — invokes the `yumney-migrations` Container Apps Job.
- `Verify Postgres state` — fails the run loudly if any expected DB is missing.

## Step 5 — Keycloak client secret (automated)

Handled by the `Align Keycloak clients with this environment` step (see step 3). If `POST /api/v1/auth/register` still returns 503 with `Failed to obtain service account token. Status: Unauthorized` in the `users-api` logs, check that the step ran and that `secrets.YUMNEY_API_CLIENT_SECRET` in the `staging` environment matches the `keycloak--clientsecret` secret of the `users-api` Container App.

## Step 6 — end-to-end smoke

Drive the staging frontend in a browser (or `curl` the gateway) and confirm:

- `GET /` returns the shell with title `Sign In — Yumney`
- `GET /session/login` redirects to the **new** Keycloak URL, and `GET /session` returns 200
- `GET <keycloak>/realms/yumney/.well-known/openid-configuration` returns 200
- Login via UI works for the seeded `testuser` / `admin` users (passwords in `Realms/yumney-realm.json`; a production deploy leaves both out)
- A test recipe imports end-to-end (use [Wikipedia Carbonara](https://en.wikipedia.org/wiki/Carbonara) — the MCP setup sample URL was stale until 2026-05-23)
