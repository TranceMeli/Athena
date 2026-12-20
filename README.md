# ATHENA

![Nuxt](https://img.shields.io/badge/Nuxt-4-00DC82?logo=nuxt&logoColor=white&style=for-the-badge&logoSize=auto)
![Vue](https://img.shields.io/badge/Vue-3-42B883?logo=vuedotjs&logoColor=white&style=for-the-badge&logoSize=auto)
![TypeScript](https://img.shields.io/badge/TypeScript-6-3178C6?logo=typescript&logoColor=white&style=for-the-badge&logoSize=auto)
![SCSS](https://img.shields.io/badge/SCSS-design%20tokens-CC6699?logo=sass&logoColor=white&style=for-the-badge&logoSize=auto)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white&style=for-the-badge&logoSize=auto)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-10-512BD4?logo=dotnet&logoColor=white&style=for-the-badge&logoSize=auto)
![EF Core](https://img.shields.io/badge/EF%20Core-10-512BD4?logo=dotnet&logoColor=white&style=for-the-badge&logoSize=auto)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-17-4169E1?logo=postgresql&logoColor=white&style=for-the-badge&logoSize=auto)
![Docker Compose](https://img.shields.io/badge/Docker%20Compose-dev%20setup-2496ED?logo=docker&logoColor=white&style=for-the-badge&logoSize=auto)
![Caddy](https://img.shields.io/badge/Caddy-2-1F88C0?logo=caddy&logoColor=white&style=for-the-badge&logoSize=auto)

[![CI](https://img.shields.io/github/actions/workflow/status/TranceMeli/Athena/ci.yml?branch=main&label=CI&logo=githubactions&logoColor=white&style=for-the-badge&logoSize=auto)](https://github.com/TranceMeli/Athena/actions/workflows/ci.yml)
[![Test dashboard](https://img.shields.io/badge/Test%20dashboard-live-8E2F8C?logo=githubpages&logoColor=white&style=for-the-badge&logoSize=auto)](https://trancemeli.github.io/Athena/)
[![Allure report](https://img.shields.io/badge/Allure%20report-open-6A1F68?style=for-the-badge&logoSize=auto)](https://trancemeli.github.io/Athena/report/)
![xUnit](https://img.shields.io/badge/xUnit-API%20tests-512BD4?logo=dotnet&logoColor=white&style=for-the-badge&logoSize=auto)
![Vitest](https://img.shields.io/badge/Vitest-5-6E9F18?logo=vitest&logoColor=white&style=for-the-badge&logoSize=auto)
![Playwright](https://img.shields.io/badge/Playwright-E2E-2EAD33?style=for-the-badge&logoSize=auto)

Platform for creative portfolios (working title). Vue/Nuxt frontend, ASP.NET Core API (.NET 10), PostgreSQL, S3-compatible media storage.

Status: **Phase 6 complete** (accounts, profiles, works with visibility and friend link, Discover with filters, zoom viewer, display preferences, audio works with player; upload wizard, collections and series, highlights, favorites and follows; comments with moderation, inquiry form, sharing; studio overview, account deletion, data export, cleanup job including orphaned media; plus MFA, security log, storage limit, ZIP export, hardened sign-in, imprint and privacy pages; Phase 7 is next). Overview of all documents: [docs/documents.md](docs/documents.md). Build phases and privacy plan: [docs/build-phases.md](docs/build-phases.md), diagrams: [docs/diagrams/](docs/diagrams/).

## Screenshots

Dark mode is the default look; the display mode follows the system setting and can be switched in the header. More images and the test dashboard: [docs/screenshots/](docs/screenshots/).

| Discover | Public profile |
|---|---|
| ![Discover with medium filters, search, year and sort](docs/screenshots/home.png) | ![Public profile with cover, avatar and works](docs/screenshots/profile.png) |
| **Studio overview** | **Upload wizard** |
| ![Studio overview with works, comments, inquiries and storage](docs/screenshots/studio-overview.png) | ![Upload wizard for a new work](docs/screenshots/upload-wizard.png) |
| **Account and security** | **Display preferences** |
| ![Account page with password, two-step verification and sessions](docs/screenshots/account.png) | ![Display preferences](docs/screenshots/preferences.png) |

## Structure

```
api/      .NET 10 solution (src/Athena.Api, tests/*)
web/      Nuxt 4 (Vue 3, TypeScript, SCSS, custom design tokens, no Tailwind)
deploy/   Docker Compose, Caddy proxy, .env.example
branding/ App icon and the scripts that start and stop ATHENA locally
docs/     Diagrams (Mermaid, see docs/diagrams), decisions, tests, privacy, screenshots
```

## Prerequisites

- .NET 10 SDK
- Node.js 24 and npm
- PostgreSQL 17 or newer (installed locally **or** via Docker)
- Optional: Docker (for `deploy/compose.yaml` with PostgreSQL, MinIO, Mailpit and the Caddy proxy)

## Quick start (without Docker, only a database is needed)

1. Create the database and user (once), matching `api/src/Athena.Api/appsettings.Development.json`:
   user `athena`, password `change-me-local-only`, database `athena`.
2. Create the tables (once, and again after every pull that adds a migration; the API does not migrate on its own):

   ```powershell
   cd api
   dotnet tool restore
   $env:ASPNETCORE_ENVIRONMENT = "Development"
   dotnet ef database update --project src/Athena.Api --startup-project src/Athena.Api
   ```

3. Start the API (port 8081):

   ```powershell
   cd api/src/Athena.Api
   dotnet run --launch-profile http
   ```

4. Start the frontend (port 3100, forwards `/api` to the API in development):

   ```powershell
   cd web
   npm install
   npm run dev
   ```

5. Open <http://localhost:3100> (Discover). The system status (API, database) is at <http://localhost:3100/status>.
6. Optional: create a test account for development (`powershell -File deploy/create-dev-user.ps1`), credentials in [deploy/dev-test-account.md](deploy/dev-test-account.md).

`branding/start-athena.ps1` does steps 3 to 5 in one go (the desktop shortcut "ATHENA" runs it), `branding/stop-athena.ps1` stops both servers.

## With Docker (infrastructure and single-origin proxy)

```powershell
cd deploy
Copy-Item .env.example .env
docker compose --env-file .env up -d db minio mailpit proxy
```

Then start the API and Nuxt natively as above and open <http://localhost:8080> (the proxy serves `/api` and Nuxt under one origin).
Mailpit: <http://localhost:8025>, MinIO console: <http://localhost:9001>.

## Tests and checks

| What | Command |
|---|---|
| API tests (unit, architecture, integration) | `dotnet test api/Athena.sln` |
| Frontend unit tests (including token contrast) | `cd web; npm test` |
| ESLint / Stylelint / types | `npm run lint`, `npm run lint:css`, `npm run typecheck` |
| E2E (Playwright, axe) | Start the environment (API and `npm run dev`), then `npm run test:e2e`. Without a browser download, use the installed Edge: `$env:E2E_BROWSER_CHANNEL="msedge"`. The tests create accounts `e2e-*@example.com` (delete them from the development database afterwards). |
| Everything plus report and dashboard (Allure) | `cd web; npm run test:report` (with E2E, the environment must run) or `npm run test:report -- --no-e2e`, then `npm run test:open` |
| Screenshots for the docs | With the environment running: `cd web; npm run docs:screenshots` |

The integration tests need a PostgreSQL database and create their own database `athena_test_*` per test class (and drop it afterwards).
The connection comes from the environment variable `TEST_DB_CONNECTION` (a user with the `CREATEDB` right; default: the local development user `athena`).
If no database is reachable they are skipped locally; in CI (`CI=true`) or with `REQUIRE_TEST_DB=1` they fail instead.

`npm run test:report` writes the raw results to `allure-results/` and the report to `allure-report/` (both in the repository root, not committed). The dashboard shows the testing pyramid, durations, the trend over the runs, the slowest tests, coverage, accessibility checks and the npm and NuGet vulnerability scans:

![Test dashboard with key figures, testing pyramid, durations, slowest tests and quality](docs/screenshots/test-dashboard.png)

The CI runs all suites on every push to `main` and publishes the dashboard on GitHub Pages: <https://trancemeli.github.io/Athena/> (the Allure report is under `report/`).

Details and counts: [docs/tests.md](docs/tests.md).

## Database migrations

The EF tool is pinned as a local tool in the repo (`dotnet tool restore`).

```powershell
cd api
dotnet tool restore
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet ef migrations add NameOfTheMigration --project src/Athena.Api --startup-project src/Athena.Api --output-dir Infrastructure/Persistence/Migrations
dotnet ef database update --project src/Athena.Api --startup-project src/Athena.Api
```

A test fails if the model was changed without creating a migration.

## Authentication (overview)

- The access token (JWT, 15 min) and the refresh token (random, stored only as a hash) live in HttpOnly cookies, never in browser storage.
- State-changing requests (`POST`, `PUT`, `PATCH`, `DELETE`) need a CSRF token in the header `X-XSRF-TOKEN`:
  first `GET /api/auth/csrf`, fetch it again after login and logout (the token is bound to the sign-in state).
- Refresh tokens rotate on every renewal. A reused token (after a 10 s grace period) revokes the whole session.
- Sessions can be revoked individually (`GET/DELETE /api/auth/sessions`); a revocation takes effect immediately.
- Roles: `User` (every user) and `Admin`. There is no automatic first admin yet; administration follows later.
- Two-step verification (TOTP) is optional for users and required for admin endpoints. Setting it up needs the current password, and every code is accepted only once.
- Changing the password or turning two-step verification on or off signs out all other devices; confirming an email change signs out every device.
- Passwords are checked locally against common words, keyboard patterns and the own email address, and hashed with PBKDF2-SHA512 (210,000 iterations; older hashes are upgraded at the next sign-in).

## Media in development

Uploaded profile images are stored locally in `api/src/Athena.Api/.media/` and served via `/api/media/...`. Images are checked (format by content, size and pixel limits),
cropped, resized and saved again as WebP; EXIF and GPS data are lost in the process, and the original is not kept.
In production an S3-compatible store (for example R2) replaces the local folder behind the same interface (`IMediaStorage`).

## Email in development

As long as no mail server is connected, the API writes every mail (for example the confirmation link) as a text file to
`api/src/Athena.Api/.dev-mail/` and to the log. Real sending (SMTP or a provider) comes before the first deployment.

## Configuration

Everything operation-specific comes from environment variables (see `deploy/.env.example`). The API validates the configuration at startup and
aborts with a clear message if something is missing or unsafe in production (for example a signing key that is too short
or a development signing key).

## Conventions

- Code, tables, endpoints, UI, API messages, system mails, comments and documentation are all English (UI texts in `web/i18n/locales/en.json`). More languages are prepared, see `docs/build-phases.md`, section 7.
- Colors only through tokens (`web/app/assets/styles/tokens.css`); Stylelint forbids hex values in components.
- Public pages use SSR, `/studio/**` and `/account/**` run as an SPA.
- Feature modules in `api/src/Athena.Api/Features/*` must not reference each other (architecture test).
- Commit messages are English.
