# ATHENA

Platform for creative portfolios (working title). Vue/Nuxt frontend, ASP.NET Core API (.NET 10), PostgreSQL, S3-compatible media storage.

Status: **Phase 6 complete** (accounts, profiles, works with visibility and friend link, Discover with filters, zoom viewer, display preferences, audio works with player; upload wizard, collections and series, highlights, favorites and follows; comments with moderation, inquiry form, sharing; studio overview, account deletion, data export, cleanup job including orphaned media; plus MFA, security log, storage limit, ZIP export; Phase 7 is next). Build phases and privacy plan: [docs/build-phases.md](docs/build-phases.md), diagrams: [docs/diagrams/](docs/diagrams/).

## Structure

```
api/      .NET 10 solution (src/Athena.Api, tests/*)
web/      Nuxt 4 (Vue 3, TypeScript, SCSS, custom design tokens, no Tailwind)
deploy/   Docker Compose, Caddy proxy, .env.example
branding/ App icon and the scripts that start and stop ATHENA locally
docs/     Diagrams (Mermaid, see docs/diagrams), decisions, tests, privacy
```

## Prerequisites

- .NET 10 SDK
- Node.js 24 and npm
- PostgreSQL 17 or newer (installed locally **or** via Docker)
- Optional: Docker (for `deploy/compose.yaml`, Testcontainers tests and MinIO/Mailpit)

## Quick start (without Docker, only a database is needed)

1. Create the database and user (once), matching `api/src/Athena.Api/appsettings.Development.json`:
   user `athena`, password `change-me-local-only`, database `athena`.
2. Start the API (port 8081):

   ```powershell
   cd api/src/Athena.Api
   dotnet run --launch-profile http
   ```

3. Start the frontend (port 3000, forwards `/api` to the API in development):

   ```powershell
   cd web
   npm install
   npm run dev
   ```

4. Open <http://localhost:3000> (Discover). The system status (API, database) is at <http://localhost:3000/status>.
5. Optional: create a test account for development (`powershell -File deploy/create-dev-user.ps1`), credentials in [deploy/dev-test-account.md](deploy/dev-test-account.md).

`branding/start-athena.ps1` does steps 2 to 4 in one go (the desktop shortcut "ATHENA" runs it), `branding/stop-athena.ps1` stops both servers.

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

The integration tests need a PostgreSQL database and create their own database `athena_test_*` per test class (and drop it afterwards).
The connection comes from the environment variable `TEST_DB_CONNECTION` (a user with the `CREATEDB` right; default: the local development user `athena`).
If no database is reachable they are skipped locally; in CI (`CI=true`) or with `REQUIRE_TEST_DB=1` they fail instead.

Details, counts and screenshots: [docs/tests.md](docs/tests.md).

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
- Two-step verification (TOTP) is optional for users and required for admin endpoints.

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
