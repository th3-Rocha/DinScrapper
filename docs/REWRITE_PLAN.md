# Jobnator v2 — Rewrite Plan

Branch: `rewrite/v2`
Goal: rebuild Jobnator as a **self-hosted, single-user** LinkedIn job hunter that does
everything v1 does, but with clean architecture, tests, a real filtering system,
and a UI in **English, Português (Brasil) and Italiano**.

---

## 1. Principles

1. **Self-hosted first.** One `docker compose up` on your own machine/server. No Heroku, no Neon,
   no cloud dependency except push delivery.
2. **Single user, but secured.** No accounts — one API token, paired to the phone via QR code.
   Nothing is reachable without the token (v1 had an open API with `AllowAnyOrigin`).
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
| docker-compose | Kept, simplified, with `.env.example` |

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
- Saves an HTML snapshot of pages that failed to parse (last 20) for debugging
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
              │  INotifier             │  ExpoPushNotifier (+ optional NtfyNotifier)
              └────────────────────────┘

   Jobnator.Api (ASP.NET Core minimal APIs, /api/v1, token auth, OpenAPI)
        ▲                ▲                 ▲
     mobile           desktop        omarchy widget
        └──── packages/api-client (TS types generated from OpenAPI) ────┘
```

### Why HTTP + AngleSharp first
LinkedIn's guest endpoints (`/jobs-guest/jobs/api/seeMoreJobPostings/search` and
`/jobs-guest/jobs/api/jobPosting/{id}`) return plain HTML fragments. Parsing them with AngleSharp
is roughly 10× lighter than running Chromium. Playwright stays as a fallback source behind the same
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
  docker-compose.yml
  .env.example
docs/
  REWRITE_PLAN.md
  self-hosting.md             # setup, Tailscale / remote access, backups
.github/workflows/ci.yml      # build + test server, typecheck apps (replaces the Heroku deploy)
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
GET    /pair                       QR (URL + token) — only from localhost/LAN, also printed in logs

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
| Data | EF Core + **SQLite** (Postgres still possible via provider switch) | Single user, one file in a volume, trivial backups, one fewer container |
| HTML | AngleSharp; Playwright fallback | Lighter, testable on fixtures |
| Scheduling | `BackgroundService` + `PeriodicTimer` + `Channel` for manual triggers | No extra dependency needed |
| Logging | Built-in `ILogger`, structured, English messages | |
| Tests | xUnit + FluentAssertions + WebApplicationFactory | |
| Mobile | Expo SDK (current), Expo Router, TanStack Query (with offline persistence), i18next + expo-localization, expo-secure-store for the token, NativeWind | Caching, retries and i18n handled properly |
| Desktop | Electron + React + same api-client + i18n packages | Code reuse |
| JS monorepo | npm workspaces | Shared types/translations, Expo supports it |
| Push | Expo Push (current flow); optional ntfy provider | Works with the existing APK |
| Remote access | Documented: Tailscale (recommended) or a Cloudflare Tunnel | Phone reaches home server anywhere, no open ports |

---

## 9. Phases

Each phase ends with something that runs, and is committed separately on `rewrite/v2`.

**Phase 0 — Foundation**
- Solution and project skeletons, `deploy/docker-compose.yml`, `.env.example`, CI (build + test)
- EF Core model + initial migration, seeding (default profile + v1 rules)
- Token auth, `/health`, `/pair` with QR (URL + token)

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

**Phase 4 — Desktop + Omarchy widget** (depending on your answer below)
- Desktop: rebuilt on the api-client/i18n packages, tray, polling (or SSE), native notifications,
  auto-open in browser (using `execFile`/`shell.openExternal`, no shell string building), autostart
- Omarchy widget: new endpoints + token, keeps the multi-monitor open lock

**Phase 5 — Cutover**
- `docs/self-hosting.md` (install, Tailscale, backup/restore of the SQLite volume, updating)
- New README in English (short sections in PT/IT optional)
- Delete `backend/`, old `mobile/`, old `desktop/`, `heroku.yml`, Heroku workflow, `job.html` (moved into fixtures)
- Merge `rewrite/v2` → `main`

---

## 10. Open questions

1. **Clients** — keep the desktop app and the Omarchy widget, or focus on server + mobile only?
2. **Database** — SQLite (recommended) or keep Postgres?
3. **Push** — keep Expo Push, or also add ntfy (fully self-hosted, needs the ntfy app)?
4. **Remote access** — how does the phone reach the server outside home (Tailscale, Cloudflare Tunnel, open port)?
