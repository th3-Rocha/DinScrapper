# Jobnator v2 — server

ASP.NET Core (.NET 10) API + background scraper. Production: Heroku container + Neon Postgres.
See [`docs/REWRITE_PLAN.md`](../docs/REWRITE_PLAN.md) for the design.

```
src/Jobnator.Core            domain entities, rules, classifiers (no dependencies)
src/Jobnator.Infrastructure  EF Core + Npgsql, migrations, scraping, push
src/Jobnator.Api             minimal API endpoints, auth, hosting
tests/                       xUnit; Api.Tests uses Testcontainers (Docker) for Postgres
```

## Run locally

```bash
# Option A: everything in Docker
cp deploy/.env.example deploy/.env        # set JOBNATOR_API_TOKEN and PUBLIC_URL
docker compose -f deploy/docker-compose.yml up --build    # → http://localhost:5057

# Option B: only Postgres in Docker, server with dotnet
docker compose -f deploy/docker-compose.yml up -d db
cd server && dotnet run --project src/Jobnator.Api         # → http://localhost:5056
```

In Development a temporary token is generated if `JOBNATOR_API_TOKEN` is unset, and the
pairing QR is printed in the console. Migrations and seed data are applied on startup.

## Configuration

| Variable | Required | Description |
|---|---|---|
| `DATABASE_URL` | yes | Neon/Heroku `postgres://…` URL or Npgsql connection string |
| `JOBNATOR_API_TOKEN` | yes (prod) | Bearer token for the API, min. 24 chars (`openssl rand -hex 32`) |
| `PUBLIC_URL` | recommended | Base URL put in the pairing QR, e.g. `https://my-app.herokuapp.com` |
| `PORT` | no | Set by Heroku; defaults to 5056 |
| `MIGRATE_ON_STARTUP` | no | Default `true` |

## Endpoints so far

| | |
|---|---|
| `GET /health` | liveness, no database access (safe for uptime pingers) |
| `GET /health/ready` | checks the database |
| `GET /pair?key=<token>` | pairing page with the QR for the phone |
| `GET /api/v1/ping` | token check for the apps |

## Common tasks

```bash
dotnet test
dotnet ef migrations add <Name> -p src/Jobnator.Infrastructure -s src/Jobnator.Infrastructure -o Persistence/Migrations
```
