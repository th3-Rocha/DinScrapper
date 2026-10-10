# Deployment

Production runs the server on **Heroku** (container stack) with a **Neon** Postgres database.
The phone app, desktop app and Omarchy widget connect to it with the API token.

## Server configuration (Heroku config vars)

| Variable | Required | Value |
|---|---|---|
| `DATABASE_URL` | yes | Neon → Connect → *Pooled connection*. URL (`postgresql://…?sslmode=require`) or Npgsql format |
| `JOBNATOR_API_TOKEN` | yes | `openssl rand -hex 32` — the server refuses to start without it (min. 24 chars) |
| `PUBLIC_URL` | recommended | `https://<app>.herokuapp.com` — goes into the pairing QR |
| `EXPO_ACCESS_TOKEN` | no | Only if "Enhanced push security" is enabled in your Expo account |

Migrations run automatically on startup. v2 keeps its own migration history table
(`__jobnator_migrations`), so it can share a database with old v1 tables.

**Dyno:** use **Basic**. Eco dynos sleep after 30 minutes without HTTP traffic, which stops the
scheduler. On Eco, point an uptime pinger at `GET /health` every ~20 minutes (it doesn't touch
the database, so Neon can still suspend).

## Deploying

**From GitHub (normal flow):** every push to `main` that touches `server/` runs the tests and,
if they pass, builds the image, pushes it to the Heroku registry and releases it
(`.github/workflows/deploy.yml`). Repository secrets: `HEROKU_API_KEY`, `HEROKU_APP_NAME`.

**From your machine:**

```bash
cp deploy/.env.production.example deploy/.env.production   # fill it in (git-ignored)
heroku login                                               # or set HEROKU_API_KEY in the file
./deploy/heroku-deploy.sh
```

The script creates the app if needed, sets the config vars, builds and pushes the image,
releases it and waits for `/health/ready`. Rollback: `heroku releases:rollback -a <app>`.

## Pairing the clients

Open `https://<app>.herokuapp.com/pair?key=<JOBNATOR_API_TOKEN>` on your computer:

- **Phone:** scan the QR code in the app (or with the camera — it opens `jobnator://pair?...`).
- **Desktop / Omarchy widget:** paste the server URL and token (or the `jobnator://pair?...` link).

## Job boards

| Board | Region | Notes |
|---|---|---|
| LinkedIn | worldwide | public guest pages; backs off and retries on HTTP 429 |
| Gupy | Brazil | public search page data |
| Talent.com | Italy, Brazil, Portugal, Spain… | aggregator; the country site is chosen from the search location; works from Heroku |
| Himalayas | remote, worldwide | public JSON API; country restrictions are matched against the search location |
| Jobrapido | Italy | **blocks Heroku/AWS IP addresses** (HTTP 403). Works when the server runs on a residential IP (local docker-compose) |

## Local development

```bash
cp deploy/.env.example deploy/.env           # JOBNATOR_API_TOKEN, PUBLIC_URL
docker compose -f deploy/docker-compose.yml up --build    # server on :5057, Postgres on :5433

npm install                                   # JS workspaces (apps/*, packages/*)
npm run start --workspace @jobnator/mobile    # Expo
npm run dev --workspace @jobnator/desktop     # Electron
```

## Building the clients

- **Android APK:** `cd apps/mobile && npx eas-cli@latest login && npm run build:apk` (EAS `preview` profile).
  The app keeps the v1 identity (`com.dknoob.jobnator`, same EAS project and Firebase config),
  so it installs as an update and push keeps working.
- **Desktop:** `npm run dist:linux --workspace @jobnator/desktop` (AppImage in `apps/desktop/dist/`).
- **Omarchy widget:** copy `apps/omarchy-plugin/*` to `~/.config/omarchy/plugins/rocha.jobnator/`
  (hot-reloads; `omarchy-shell shell rescanPlugins` forces it). Settings live in
  `~/.config/jobnator/settings.json`.
