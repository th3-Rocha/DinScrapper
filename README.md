# Jobnator

Personal job hunter: a server searches **LinkedIn, Gupy, Talent.com, Himalayas and Jobrapido** on a schedule,
classifies each job (language, remote/hybrid/on-site, applicants, match with your skills),
filters out what you don't want and pushes the rest to your phone.
Interface in **English, Português (Brasil) and Italiano**.

```
server/                 ASP.NET Core 10 API + scraper (Heroku + Neon Postgres)
apps/mobile/            Expo app (Android) — main client
apps/desktop/           Electron tray app
apps/omarchy-plugin/    Omarchy bar widget
packages/shared/        API types/client and translations shared by the JS apps
deploy/                 docker-compose for local dev, Heroku deploy script
docs/                   rewrite plan and deployment guide
```

## Features

- **Search profiles:** several searches, each with its own keywords, location, boards,
  workplace types, accepted languages, applicant limit and schedule.
- **Filters:** drop, hide or always allow jobs by company, title, description or location
  (contains / whole word / exact / regex), global or per search, with a dry-run test.
  One tap from a job: *block this company* / *block this word*.
- **Classification:** job language (en/pt/it), workplace type, applicant count, posting time,
  match score from your skills; reposts across boards are detected.
- **Tracking:** new → seen → saved → applied / dismissed, with notes. Saved and applied jobs
  are never cleaned up.
- **Notifications:** Expo push per job or as a digest, filtered by language, workplace, board,
  match, applicants and Easy Apply; quiet hours; Save/Dismiss buttons on the notification;
  health alert when a board keeps failing (layout change, blocking).
- **Activity:** run history per board, jobs per day, why jobs were filtered, top companies.
- **Secure by default:** every endpoint requires the API token; pairing by QR code.

## Getting started

See [docs/deployment.md](docs/deployment.md) for Heroku/Neon setup, local development and
building the apps. The design is described in [docs/REWRITE_PLAN.md](docs/REWRITE_PLAN.md).

```bash
cd server && dotnet test                     # server tests (Docker needed for the DB tests)
npm install && npm run typecheck             # JS apps
```
