# ATHENA documentation

This is the entry point to everything that is written down about ATHENA, a platform for creative portfolios (working title). It says what the system is, how the pieces fit together, and which document answers which question. It does not repeat the other documents; it points to them.

Status: 2026-12-17. Build phases 0 to 6 are done, Phase 7 onward is planned. The project runs locally only; the operator in the legal texts is a fictitious company (ArtHeart GmbH, Karlsruhe).

## 1. Which document answers what

| I want to know … | Read |
|---|---|
| How to install, start and test the project | [../README.md](../README.md) |
| What was built in which phase, what is open, privacy status per topic | [build-phases.md](build-phases.md) |
| How the system is designed (data model, use cases, sequences, modules) | [diagrams/](diagrams/README.md) |
| What is tested, how, and what is not covered | [tests.md](tests.md) |
| Which personal data is processed, why, for how long | [privacy/records-of-processing.md](privacy/records-of-processing.md) |
| How to sign in locally with a test or admin account | [../deploy/dev-test-account.md](../deploy/dev-test-account.md) |
| How the local environment runs in containers (proxy, database, object storage, mail catcher) | [../deploy/compose.yaml](../deploy/compose.yaml), [../deploy/Caddyfile](../deploy/Caddyfile) |
| Which settings the API reads | [../deploy/.env.example](../deploy/.env.example) and `api/src/Athena.Api/Common/Configuration/` |
| What the privacy policy and imprint say to visitors | the pages `/privacy` and `/imprint` (`web/app/pages/`), operator data in `web/app/utils/operator.ts` |

`web/README.md` is still the Nuxt starter text and says nothing about ATHENA; the root README is the one to use.

## 2. What ATHENA is

Artists of different disciplines (music and audio, traditional art, digital art and illustration, photography, 3D and CGI, motion design and video) present their work in a profile and gallery. Visitors browse on Discover, view works in a zoom viewer or play audio, comment, send inquiries to the artist, and keep favorites. The platform deliberately has **no tracking, no advertising, no counters about other users and no marketplace**.

Main areas:

| Area | Address | Audience |
|---|---|---|
| Discover (start page), filters by medium, search, year, sorting | `/` | everyone |
| Artist profile and work pages | `/@username`, `/@username/work-slug`, collections `/@username/c/collection-slug` | everyone (server-rendered) |
| Friend links for private works and collections | `/s/token`, `/sc/token/...` | whoever holds the link |
| Studio: overview, works, upload wizard, collections, profile, inbox | `/studio/**` | signed-in artists |
| Account: password, email, sessions, two-step verification, data export, delete account | `/account` | signed-in users |
| Favorites, display settings | `/favorites`, `/preferences` | users, everyone |
| Admin: reports and security log | `/admin/**` | administrators with two-step verification |
| Imprint, privacy policy, terms (placeholder), system status | `/imprint`, `/privacy`, `/terms`, `/status` | everyone |

## 3. Architecture in one page

```mermaid
flowchart LR
    Browser["Browser"] -->|"pages"| Nuxt["Nuxt 4 frontend<br/>public pages SSR,<br/>studio and account SPA"]
    Browser -->|"/api, HttpOnly cookies"| Api["ASP.NET Core API (.NET 10)<br/>modular monolith"]
    Nuxt -->|"SSR fetches public data"| Api
    Api --> Db[("PostgreSQL")]
    Api --> Media[/"Media storage<br/>local disk today,<br/>S3-compatible later"/]
    Api --> Mail[/"Mail<br/>files today,<br/>SMTP later"/]
```

- **Frontend** (`web/`): Nuxt 4, Vue 3, TypeScript, SCSS with design tokens (no Tailwind). Colors only through `web/app/assets/styles/tokens.css`; Stylelint forbids color values elsewhere. English only (`web/i18n/locales/en.json`). Dark and light mode, display preferences for reduced motion, text size and contrast.
- **API** (`api/src/Athena.Api`): one deployable unit split into feature modules under `Features/` (Identity, Profiles, Disciplines, Media, Works, Social, Conversations, Health). Modules must not reference each other; they talk through interfaces in `Common/Contracts`. An architecture test enforces this. Details: [diagrams/07-backend-modules.md](diagrams/07-backend-modules.md).
- **Database**: PostgreSQL, EF Core with migrations. A test fails if the model changes without a migration.
- **Media**: images and audio are checked by content, re-encoded and stripped of metadata (EXIF, GPS, audio tags); the original is not kept. Behind the interface `IMediaStorage`, so object storage can replace the local folder.
- **Ports in development**: API 8081, frontend 3100 (3000 is deliberately not used; another app may run there), optional proxy 8080.

More: [diagrams/05-deployment.md](diagrams/05-deployment.md), [diagrams/01-domain-model.md](diagrams/01-domain-model.md).

## 4. Security and privacy in short

Authentication in [../README.md](../README.md#authentication-overview) and [diagrams/03-auth-sequence.md](diagrams/03-auth-sequence.md). The points that matter most:

- **Tokens**: a short-lived access token (JWT, 15 minutes) and a rotating refresh token (stored only as a hash) in HttpOnly cookies. A reused refresh token revokes the whole session. Every request checks that its session is still active, so revocation is immediate.
- **CSRF**: every state-changing request needs the header `X-XSRF-TOKEN` and an allowed origin.
- **Passwords**: at least 12 characters, a local check against common passwords and patterns, PBKDF2-SHA512 with 210,000 iterations (older hashes are upgraded at the next sign-in), lockout after five failed attempts, equal answers for unknown and wrong accounts.
- **Two-step verification (TOTP)**: optional, required for admin endpoints. Setting it up needs the password, and every code works only once. Recovery codes are single-use.
- **Sessions end** after a password change, an email change and a change of two-step verification (see [tests.md](tests.md), `AuthHardeningTests`).
- **Privacy by design**: no IP addresses in the database, no analytics, no third-party requests, fonts self-hosted, only technically necessary cookies and local storage (so no cookie banner). Data export (JSON and ZIP), account deletion with immediate removal, cleanup jobs for deleted works, abandoned drafts and orphaned media, security log kept for 365 days.

What is **not** done yet: forwarding of the client IP behind a proxy, security headers (HSTS, CSP, and others), rate limits on upload and work endpoints, a systematic check for access to other people's objects (IDOR), a comparison with OWASP ASVS, TLS, backups, log policy, real mail sending, and the legal review. Phase 8 in [build-phases.md](build-phases.md) lists them; the privacy status per topic is in its section 2.

## 5. Conventions

- Code, API messages, system mails, comments, documentation and commit messages are English. Reserved German route names (`konto`, `impressum`, and so on) stay blocked as usernames.
- Public pages use SSR; `/studio/**` and `/account/**` run as an SPA.
- Error answers of the API carry stable machine-readable codes (`ProblemCodes`); the frontend relies on the codes, not on texts.
- Every pull request or commit that changes data, services or cookies updates [privacy/records-of-processing.md](privacy/records-of-processing.md).
- Diagrams are updated first when the concept or data model changes (Mermaid, [diagrams/README.md](diagrams/README.md)).
- Commits are made only when asked for, with the line `Co-Authored-By: Claude Sonnet 5.5 <noreply@anthropic.com>` at the end when Claude wrote the change.

## 6. Everyday tasks

| Task | How |
|---|---|
| Start and stop locally | `branding/start-athena.ps1` and `branding/stop-athena.ps1` (desktop shortcut "ATHENA" runs the first) |
| Create a test or admin account | `powershell -File deploy/create-dev-user.ps1` (add `-Admin` for the admin); credentials in [../deploy/dev-test-account.md](../deploy/dev-test-account.md) |
| Run all checks | `dotnet test api/Athena.sln`, then in `web`: `npm test`, `npm run lint`, `npm run lint:css`, `npm run typecheck`, `npm run test:e2e` |
| Regenerate the screenshots in `docs/screenshots` | `npm run docs:screenshots` in `web` (needs both servers running; dark mode) |
| Add a migration | see the section "Database migrations" in [../README.md](../README.md#database-migrations); apply it to the development database with `dotnet ef database update` (migrations are not applied automatically) |
| Remove the accounts that E2E tests created | `delete from users where email like 'e2e-%@example.com'` in the development database |

The API must not run while `dotnet build` or `dotnet test` builds it; otherwise the running program locks its own files.

## 7. Where the project stands

| Phase | Content | Status |
|---|---|---|
| 0 to 2 | Foundation, identity, profiles | done |
| 3, 3b, 3c, 3d | Works and media, gallery and viewer, audio, upload wizard | done |
| 4 | Collections, series, highlights, favorites and follows | done |
| 5 | Comments, moderation, reports, inquiries, sharing | done |
| 6 | Studio overview, deletion, export, cleanup, MFA, security log | done |
| 7, 7b | Extended Discover, notifications | planned |
| 8 | Deployment readiness (hosting, TLS, mail, backups, legal review) | planned |
| later | German version | open |

The full table with decisions is in [build-phases.md](build-phases.md), section 1.

## 8. Known gaps in the documentation itself

- `web/README.md` is the unchanged Nuxt starter text.
- The terms of use (`/terms`) are still a placeholder page.
- The privacy policy and imprint are drafts for a fictitious operator and describe some operation that does not exist yet (EU hosting, log retention, mail provider). They need the real operator data and a legal review before a launch.
- `docs/tests.md` records that the end-to-end tests were last run in full on 2026-12-13.
