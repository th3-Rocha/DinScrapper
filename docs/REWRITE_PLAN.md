# Jobnator v2 — Rewrite Plan

Branch: `rewrite/v2`
Goal: rebuild Jobnator as a **personal, single-user** LinkedIn job hunter that does
everything v1 does, but with clean architecture, tests, a real filtering system,
and a UI in **English, Português (Brasil) and Italiano**.

---

## 1. Principles

1. **Runs on Heroku + Neon, like v1.** Production is a Heroku container dyno with a Neon
   Postgres database. The same image also runs locally with `docker compose` (Postgres container)
   for development. See §8.1 for the Heroku/Neon constraints that shape the design.
2. **Single user, but secured.** No accounts — one API token, paired to the phone via QR code.
   Nothing is reachable without the token. This matters more on Heroku: v1's API is public on
   the internet with `AllowAnyOrigin`, so anyone with the URL can delete jobs or change settings.
3. **Rules are data, not code.** Every filter that was hardcoded in v1 (BairesDev, "suporte",
   "Over 200 applicants"…) becomes an editable rule in the app.
4. **Language-agnostic core.** The server stores codes (`Remote`, `pt`, `Applied`), clients translate.
   The scraper understands LinkedIn pages served in EN / PT / IT.
5. **Fail loudly.** If LinkedIn changes its HTML, you get a push saying so — not a silent
   "0 new jobs" forever.
6. **Tested where it matters.** Classification, language detection, rule matching and the HTML
   parser run against saved fixture pages.

---

## 2. Feature parity checklist (everything v1 does)

| v1 feature | v2 equivalent |
|---|---|
| Scheduled scrape every N minutes | Scheduler per search profile, with random jitter |
| Manual "Scrape now" + status/last result | `POST /scrape-runs` + run history with per-run stats |
| Keywords / location / workplace filter | **Search profiles** (many, not one) |
| Strict title mode (`title:(...)`) | Explicit "title must contain" list per profile |
| Hardcoded junk filter (company/title words) | **Blacklist rules** (seeded with v1's list) |
| Drop jobs with >200 applicants | `MaxApplicants` per profile (numeric, parsed) |
| English detection | Language detection **en / pt / it / unknown** |
| Workplace classification (Remoto/Híbrido/Presencial/Indefinido) | Same, multilingual, JSON-LD first |
| Push for new "local" jobs | Notification rules (languages, quiet hours, digest) |
| Delete jobs older than 24h | Configurable retention; **saved/applied jobs are kept** |
| QR code pairing | QR contains URL **+ token** |
| Mobile: list, tabs, sort, open link, delete all, settings, test push | All kept, plus job detail, search, statuses |
| Desktop tray app: polling, native notifications, auto-open Chrome, autostart | Ported to the new API (see §9 open questions) |
| Omarchy bar widget with popup feed and auto-open lock | Ported to the new API |
| Heroku container deploy on push to `main` + Neon database | Kept; workflow also runs tests before deploying |
| docker-compose | Kept for local development, with `.env.example` |

---

## 3. New features

### Filtering & curation
- **Blacklist / allowlist rules**
  - Target: `Company`, `Title`, `Description`, `Location`
  - Match: `Contains`, `Exact`, `Regex`, `WholeWord` (case/accent-insensitive)
  - Action: `Drop` (never saved), `Hide` (saved but hidden, can be reviewed), `Allow` (bypasses other rules)
  - Scope: global or per search profile
  - Hit counter, so you can see which rules actually work
  - One-tap from a job card: **"Block this company"**, **"Block word in title"**
- **Search profiles** — e.g. ".NET Brazil remote", "Backend Italy hybrid". Each has its own keywords,
  location, workplace types, accepted languages, max applicants, interval, enabled flag.
- **Duplicate/repost detection** — same company + normalized title within N days is treated as a repost.
- **Highlight keywords** — your skills (`C#`, `.NET`, `Postgres`…) are highlighted in descriptions,
  and a simple match score is shown on cards.

### Job tracking
- Statuses: `New → Seen → Saved → Applied` or `Dismissed`
- Saved/Applied jobs are never deleted by retention cleanup
- Optional personal note per job
- Swipe actions on mobile (save / dismiss)

### Notifications
- Choose which languages notify (e.g. only pt + it)
- Quiet hours (no pushes 23:00–08:00, delivered as a digest afterwards)
- Mode: one push per job, or one digest per run
- Push opens the **job detail** in the app (deep link), with "Save" / "Dismiss" action buttons
- Push text is in your chosen language
- **Health alerts**: push when there is a CAPTCHA/auth wall, or N runs in a row find 0 cards or
  fail to parse (= LinkedIn probably changed its layout)

### Operations
- Run history screen: cards found / new / filtered (with reason) / errors / duration
- Saves an HTML snapshot of pages that failed to parse (last 20, stored in the database because
  Heroku's filesystem is wiped on restart) for debugging
- Pagination: fetch more than the first page of results (configurable max)
- Basic stats: jobs per day, top companies, filter reasons
- Export / import of profiles + rules + settings (JSON) for backup
- `GET /health` for monitoring

### Internationalization
- UI in **en**, **pt-BR**, **it** (mobile, desktop, widget); defaults to the device language and can be changed in settings
- Server-side push text in the same 3 languages
- Scraper parses LinkedIn labels in all 3 languages (e.g. "Employment type" / "Tipo de emprego" /
  "Tipo di impiego", "Over 200 applicants" / "Mais de 200 candidaturas" / "Oltre 200 candidati",
  "2 hours ago" / "há 2 horas" / "2 ore fa")

---

## 4. Architecture

```
                LinkedIn (public guest pages)
                          │
              ┌───────────▼────────────┐
              │  IJobSource            │  GuestApiJobSource (HttpClient + AngleSharp)
              │                        │  PlaywrightJobSource (fallback)
              └───────────┬────────────┘
                          │ RawJob
              ┌───────────▼────────────┐
              │  Pipeline (Core)       │  normalize → classify (language, workplace,
              │                        │  applicants, posted-at) → dedupe → rules → persist
              └───────────┬────────────┘
                          │ domain events (JobsDiscovered, ScrapeHealthDegraded)
              ┌───────────▼────────────┐
              │  INotifier             │  ExpoPushNotifier                         
              └────────────────────────┘

   Jobnator.Api (ASP.NET Core minimal APIs, /api/v1, token auth, OpenAPI)
        ▲                ▲                 ▲
     mobile           desktop        omarchy widget
        └──── packages/api-client (TS types generated from OpenAPI) ────┘
```

### Why HTTP + AngleSharp first
LinkedIn's guest endpoints (`/jobs-guest/jobs/api/seeMoreJobPostings/search` and
`/jobs-guest/jobs/api/jobPosting/{id}`) return plain HTML fragments. Parsing them with AngleSharp
is roughly 10× lighter than running Chromium, which matters on a 512 MB Heroku dyno. Playwright stays as a fallback source behind the same
interface. **Phase 1 starts with a spike to confirm this still works**; if it doesn't, Playwright
becomes the only source and nothing else changes.

---

## 5. Repository layout

```
server/
  Jobnator.sln
  src/
    Jobnator.Core/            # entities, enums, rules engine, classifiers, pipeline, interfaces
    Jobnator.Infrastructure/  # EF Core, job sources, parsers, notifiers, scheduler
    Jobnator.Api/             # endpoints, auth, OpenAPI, hosted services, Program.cs
  tests/
    Jobnator.Core.Tests/            # classifiers, rules, language detection
    Jobnator.Infrastructure.Tests/  # parser tests on fixtures/{en,pt,it}/*.html
    Jobnator.Api.Tests/             # WebApplicationFactory integration tests
  Dockerfile
apps/
  mobile/                     # Expo (rebuilt)
  desktop/                    # Electron (ported)
  omarchy-plugin/             # QML widget (ported)
packages/
  api-client/                 # generated TS types + small fetch wrapper
  i18n/                       # shared en / pt-BR / it JSON translations
deploy/
  docker-compose.yml          # local dev: Postgres + server
  .env.example
docs/
  REWRITE_PLAN.md
  deployment.md               # Heroku + Neon setup, config vars, pairing, local dev
heroku.yml                    # points to server/Dockerfile
.github/workflows/
  ci.yml                      # every push/PR: build + test server, typecheck apps
  deploy.yml                  # push to main: tests → build image → push to Heroku → release
```

The old `backend/`, `mobile/` and `desktop/` folders stay until parity is reached, so they can be
compared side by side, and are deleted in the last phase.

---

## 6. Data model

```
SearchProfile   Id, Name, Keywords, Location, WorkplaceTypes (flags), TitleMustContain[],
                AcceptedLanguages (flags), MaxApplicants?, MaxPages, IntervalMinutes,
                Enabled, CreatedAt

Job             Id, LinkedInId (unique), ProfileId, Title, Company, Location,
                WorkplaceType (Remote|Hybrid|OnSite|Unknown), EmploymentType,
                Language (En|Pt|It|Unknown), IsEasyApply, ApplicantCount?, ApplicantCountRaw,
                PostedAt?, Description, Url, MatchScore, ScrapedAt,
                Status (New|Seen|Saved|Applied|Dismissed|Hidden), StatusChangedAt,
                HiddenByRuleId?, Note?, DuplicateOfJobId?

FilterRule      Id, ProfileId? (null = global), Target, MatchType, Value, Action,
                Enabled, HitCount, LastHitAt, CreatedAt

ScrapeRun       Id, ProfileId, StartedAt, FinishedAt, Status (Ok|Empty|Captcha|AuthWall|
                Timeout|Error), CardsFound, New, Skipped, FilteredByReason (json), ParseErrors,
                ErrorMessage, Source (GuestApi|Playwright)

Device          Id, Name, Platform, PushToken, Language, NotificationsEnabled,
                CreatedAt, LastSeenAt

AppSettings     (single row) Language, RetentionDays, QuietHoursStart/End, NotificationMode
                (PerJob|Digest), HighlightKeywords[], HealthAlertThreshold
```

v1's hardcoded filters are seeded as default rules: company `BairesDev`; title words `suporte`,
`help desk`, `vendas`, `atendimento`, `professor`, `tutor`; and `MaxApplicants = 200` on the default profile.

---

## 7. API (v1)

All under `/api/v1`, `Authorization: Bearer <token>` except `/health` and pairing.

```
GET    /health
GET    /pair?key=<token>           QR page (URL + token); you open it in your PC browser and scan with the phone
GET    /health/ready               checks the database (/health itself never touches it, so pingers don't keep Neon awake)
GET    /api/v1/ping                lets the apps verify URL + token

GET    /jobs?status=&language=&workplace=&profileId=&q=&sort=&cursor=
GET    /jobs/{id}
PATCH  /jobs/{id}                  { status?, note? }
POST   /jobs/{id}/block            { target: company|title, value? } → creates rule + hides job
DELETE /jobs?status=New            bulk clear

GET/POST/PUT/DELETE /profiles[/{id}]
GET/POST/PUT/DELETE /rules[/{id}]
POST   /rules/test                 dry-run a rule against stored jobs → how many would match

POST   /scrape-runs                { profileId? }  trigger now
GET    /scrape-runs?limit=         history
GET    /scrape-runs/current        running status

GET/PUT /settings
POST   /devices                    register/update push token + language
POST   /devices/{id}/test         test notification

GET    /stats
GET    /export   POST /import
```

Pagination: cursor-based. Errors: RFC 7807 `ProblemDetails`. Request validation with FluentValidation
or minimal-API filters.

---

## 8. Tech choices

| Area | Choice | Why |
|---|---|---|
| Server | .NET 10, minimal APIs, built-in OpenAPI | Already used in v1, fast, one container |
| Data | EF Core + **PostgreSQL** (Neon in production, container locally) | Same as v1; Heroku has no persistent disk |
| Hosting | **Heroku** container dyno, built and released by GitHub Actions | Same as v1 |
| HTML | AngleSharp; Playwright fallback | Lighter, testable on fixtures |
| Scheduling | `BackgroundService` + `PeriodicTimer` + `Channel` for manual triggers | No extra dependency needed |
| Logging | Built-in `ILogger`, structured, English messages | |
| Tests | xUnit + FluentAssertions + WebApplicationFactory | |
| Mobile | Expo SDK (current), Expo Router, TanStack Query (with offline persistence), i18next + expo-localization, expo-secure-store for the token, NativeWind | Caching, retries and i18n handled properly |
| Desktop | Electron + React + same api-client + i18n packages | Code reuse |
| JS monorepo | npm workspaces | Shared types/translations, Expo supports it |
| Push | Expo Push (current flow) | Works with the existing APK |

### 8.1 Heroku + Neon constraints

| Constraint | How v2 handles it |
|---|---|
| **Eco dynos sleep** after 30 min without HTTP traffic, which stops the background scraper | Use a **Basic** dyno (never sleeps). If you stay on Eco, an external pinger (e.g. a free cron service hitting `/health` every 20 min) keeps it awake; documented as a fallback. On every start the scheduler checks the last run time and scrapes right away if a run is overdue |
| **512 MB RAM** | AngleSharp/HTTP source by default; Playwright only as fallback, with one page open at a time |
| **Ephemeral filesystem**, daily dyno restart | Nothing important is stored on disk (debug snapshots go to the DB); the scheduler survives restarts by reading `ScrapeRun` history |
| **`$PORT` assigned by Heroku** | Server binds to `PORT` (defaults to 5056 locally) |
| **Neon auto-suspends** idle compute (cold start of a few seconds) | EF Core `EnableRetryOnFailure`, longer connect timeout, Neon **pooled** connection string |
| Neon gives a `postgres://user:pass@host/db?sslmode=require` URL | `DATABASE_URL` accepts both the URL form and the Npgsql key=value form; converted on startup |
| Migrations | Applied automatically on startup (`MigrateAsync`) with a lock, so no manual `dotnet ef database update` |
| Secrets | Heroku config vars: `DATABASE_URL`, `JOBNATOR_API_TOKEN`, `PUBLIC_URL`, optional `EXPO_ACCESS_TOKEN` |
| Pairing on a remote server (no LAN) | `/pair?key=<token>` renders the QR with `PUBLIC_URL` + token. The QR is printed in the console only in Development, so the token never ends up in `heroku logs` |
| Remote access | Heroku already gives a public HTTPS URL, so the phone works on any network (no Tailscale needed) |

---

## 9. Phases

Each phase ends with something that runs, and is committed separately on `rewrite/v2`.

**Phase 0 — Foundation**
- Solution and project skeletons, `deploy/docker-compose.yml`, `.env.example`, CI (build + test)
- EF Core model + initial migration, auto-migrate on startup, seeding (default profile + v1 rules)
- `DATABASE_URL` parsing (Neon URL or Npgsql format), retry policy, `PORT` binding
- Token auth, `/health`, `/health/ready`, `/api/v1/ping`, `/pair` with QR (URL + token)
- ✅ Done when: the v2 server boots locally with docker compose **and** against a Neon branch database

**Phase 1 — Scraping core**
- Spike: confirm guest API endpoints; capture fixture pages in en/pt/it into `tests/fixtures`
- `IJobSource` implementations, parser, pagination, random delays
- Classifiers: language (stopword scoring for en/pt/it, with confidence), workplace (JSON-LD →
  LinkedIn labels → description keywords, in a per-language lexicon), applicant count → int,
  relative posted time → `PostedAt`
- Rules engine + dedupe + pipeline + `ScrapeRun` recording + failed-page snapshots
- Scheduler per profile with jitter; manual trigger
- Unit tests for everything above
- ✅ Done when: server scrapes on schedule and stores classified jobs; parser tests pass on all fixtures

**Phase 2 — API + notifications**
- All endpoints from §7, OpenAPI document, integration tests
- Devices, Expo push notifier, localized push text (en/pt/it resx), digest mode, quiet hours
- Health alerts
- Generate `packages/api-client`
- ✅ Done when: every endpoint is covered by an integration test and a test push arrives on the phone

**Phase 3 — Mobile app**
- `packages/i18n` with en / pt-BR / it
- Onboarding: scan QR (URL + token) or enter manually
- Jobs: tabs New / Saved / Applied, filters (language, workplace, profile), search, sort, swipe actions
- Job detail: highlighted description, open on LinkedIn, status, note, block company/word
- Profiles, Rules (with "test rule"), Notifications, Run history + health, Stats, App settings
  (language, theme, server, export/import)
- Push deep link + action buttons
- EAS `preview` profile → APK
- ✅ Done when: the full daily flow works on the phone in all 3 languages

**Phase 4 — Desktop + Omarchy widget**
- Desktop: rebuilt on the api-client/i18n packages, tray, polling (or SSE), native notifications,
  auto-open in browser (using `execFile`/`shell.openExternal`, no shell string building), autostart
- Omarchy widget: new endpoints + token, keeps the multi-monitor open lock

**Phase 5 — Cutover**
- `docs/deployment.md`: Neon setup (project, pooled connection string), Heroku app + config vars,
  GitHub secrets (`HEROKU_API_KEY`, `HEROKU_APP_NAME`), pairing the phone, local dev
- Update `heroku.yml` and `deploy.yml` to build `server/Dockerfile`, run tests first
- New README in English (short sections in PT/IT optional)
- Delete `backend/`, old `mobile/`, old `desktop/`, `run.sh` (replaced), `job.html` (moved into fixtures)
- Database cutover: v2 uses a **new Neon database (or Neon branch)**, so v1 keeps running untouched
  until v2 is verified; then switch the Heroku `DATABASE_URL` and merge `rewrite/v2` → `main`
  (merging triggers the Heroku deploy)

---

## 10. Decisions

| Question | Decision |
|---|---|
| Clients | **All**: server, mobile, Electron desktop, Omarchy widget |
| Database | **PostgreSQL**: Neon in production, container for local dev |
| Push | **Expo Push** |
| Hosting / remote access | **Heroku** (public HTTPS URL, works on any network) |
| Heroku dyno type | Basic recommended (Eco sleeps and stops the scraper); see §8.1 |
