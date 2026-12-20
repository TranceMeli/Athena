# Tests

Status: Phase 6 including MFA, security log, storage limit, ZIP export and cleanup of orphaned media. The medium category "Architecture" is hidden (inactive) for now. The structure of this document follows the test layers of a web application test guide (functional, API, security, performance, accessibility, compatibility and usability).

## Overview

| Level | Tool | Count | Where | What it checks |
|---|---|---|---|---|
| Architecture | xUnit + NetArchTest | 2 | `api/tests/Athena.ArchitectureTests` | Module boundaries: features use only `Common/Contracts` of other modules, never their entities or DbSets |
| Unit (API) | xUnit | 185 | `api/tests/Athena.UnitTests` | Validation, image and audio processing, configuration, username rules, storage |
| Integration (API) | xUnit + `WebApplicationFactory` + PostgreSQL | 186 | `api/tests/Athena.IntegrationTests` | All HTTP endpoints against a real database |
| Unit (Web) | Vitest | 133 | `web/tests` | Helper functions, API client, state, theme and tokens |
| E2E | Playwright (Chromium, Edge locally) | 83 | `web/e2e` | Whole flows in the browser, plus accessibility with axe |
| Static | ESLint, Stylelint, `nuxt typecheck` | – | `web` | Code style, design tokens (no color values outside the tokens), types |

Last green (2026-12-20): .NET 2 + 185 + 186, Vitest 133, E2E 83 of 83 (about 13 minutes, one worker). The E2E run happens inside `npm run test:report`, which also builds the Allure report and the dashboard (see "Test report and dashboard"). The screenshots in `docs/screenshots` date from 2026-12-20.

## Running

Prerequisite: PostgreSQL runs locally, the credentials are in `api/src/Athena.Api/appsettings.Development.json`.

```powershell
cd C:\Athena\api
dotnet test
```

```powershell
cd C:\Athena\web
npm test
npm run lint
npm run lint:css
npm run typecheck
```

For the E2E tests the API (port 8081) and the Nuxt dev server (port 3100) must be running (`branding/start-athena.ps1` starts both; port 3000 is deliberately not used because other local apps often occupy it), or by hand:

```powershell
cd C:\Athena\api\src\Athena.Api
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --no-launch-profile --urls http://localhost:8081
```

```powershell
cd C:\Athena\web
npm run dev
```

```powershell
cd C:\Athena\web
$env:E2E_BROWSER_CHANNEL = "msedge"
npm run test:e2e
```

`E2E_BROWSER_CHANNEL=msedge` (or `chrome`) uses the installed browser, so no browser download is needed. The E2E tests run one after another (one worker) because they create accounts and read mails from a shared folder. The Nuxt development error badge is hidden in the tests (`open()` in `web/e2e/helpers.ts`), because it covers footer links in the bottom corner.

After an E2E run, test accounts remain in the development database (`e2e-…@example.com`, plus `lena.hartmann@example.com` from the screenshot script). To clean up:

```sql
delete from users where email like 'e2e-%@example.com' or email = 'lena.hartmann@example.com';
```

Afterwards delete the orphaned folders under `api/src/Athena.Api/.media/profiles`.

## Coverage by test layer

Release checklist: functional, API and visual tests with every release, accessibility with every UI change, performance before big releases.

| Layer | Covered by | Status |
|---|---|---|
| Functional | E2E (forms, required fields, navigation, search and filters, sign-in and sign-out, empty states), Vitest | automated |
| Database and data integrity | Integration tests against real PostgreSQL (cascades, unique indexes, anonymization on account deletion, cleanup job) | automated |
| API | Integration tests: status codes, problem codes, validation, other people's and unknown ids, authorization per role | automated |
| Security | CSRF token required and bound to the session, rate limits, lockout after five failed attempts, refresh token rotation and reuse detection, sessions ended after password, email and MFA changes, one-time authenticator codes, weak-password check, owner checks, MFA for admin endpoints, uploads detected by content (a text file named `.png` is rejected), EXIF and GPS removed, comments rendered as text, no tokens or hashes in exports | automated, no penetration test yet |
| Accessibility | axe in light and dark mode on the main pages (the test fails on any violation), minimum target size 44 px in the styles, keyboard use in the viewer and player | automated, no screen reader pass yet |
| Visual | Screenshots of the main pages (see below), reviewed by eye | manual review |
| Performance and load | none (no budgets, no Lighthouse or k6 run yet) | not automated, planned for Phase 8 |
| Browser compatibility | E2E runs in one browser (Chromium engine, Edge locally) | not automated for Firefox, Safari and real phones |
| Usability | design review against the mockups | manual |

## Architecture tests

`FeatureBoundaryTests` makes sure the module concept holds: a feature (Identity, Profiles, Works, Media, Social, Conversations) may use only the contracts in `Common/Contracts` of other features. If a module touches entities or DbSets of another, the test fails. That keeps the modular monolith splittable later.

## Unit tests (API)

| File | Topic |
|---|---|
| `AuthValidationTests` | Email, password length, registration fields |
| `WeakPasswordValidatorTests` | common words and keyboard patterns, repeated units, runs, short numeric passwords, own email part; ordinary strong passwords pass |
| `UsernamePolicyTests` | allowed characters, reserved names |
| `ProfileValidationTests`, `WorkValidationTests` | lengths, required fields, allowed values |
| `ImageProcessorTests` | formats, dimensions, EXIF and GPS are removed, decompression bombs rejected |
| `AudioProcessorTests` | WAV and MP3, tags (metadata) are removed, broken files rejected |
| `LocalDiskMediaStorageTests` | write, read, delete, no path outside the media folder |
| `OwnerAuthorizationHandlerTests` | only the owner may change |
| `AthenaOptionsValidatorTests` | configuration with invalid values stops the startup |
| `FlatEnvironmentMappingTests` | environment variables are mapped into the configuration correctly |

## Integration tests (API)

Each test class gets its own database (`TestDatabase`), mails are intercepted (`CapturingEmailSender`). Testing happens through real HTTP calls with cookies and CSRF header (`TestClient`).

| File | Topics |
|---|---|
| `RegistrationTests`, `AuthFlowTests` | Registration without revealing known addresses, email confirmation, login, refresh rotation, reuse of a refresh token, change and reset password, change email, sessions, admin role (only with MFA) |
| `RateLimitTests` | 429 with a problem code for too many auth requests |
| `AuthHardeningTests` | Password change, email change and MFA on or off end the other sessions; MFA setup needs the password; an authenticator code works only once (also with simultaneous requests); weak passwords are refused at registration and when changing; hashes use 210,000 iterations and old ones are upgraded at the next sign-in |
| `MfaAndAuditApiTests` | Set up MFA, login with a code, recovery code (once), switch off with password and code, security log only for admins and without email addresses, ZIP export of the files |
| `StorageLimitApiTests` | Upload is rejected (`storage_limit_reached`) when the profile's storage is full |
| `ProfileApiTests` | Read and change the profile, avatar and banner, owner check, the list of disciplines (without the hidden "Architecture") |
| `WorksApiTests`, `MediaApiTests`, `AudioApiTests` | Works with visibility (private, draft, scheduled, public, friend link), image and audio upload, delivery only for authorized people |
| `CollectionsApiTests` | Collections, series, order, highlights |
| `SocialApiTests` | Favorites and follows, without public counters |
| `DiscoverApiTests` | Filters, sorting, public content only |
| `ConversationsApiTests` | Comments, replies, moderation, reports (admin), inquiry form with honeypot |
| `PrivacyApiTests` | Data export (JSON), delete account with password, deletion removes files and anonymizes comments, cleanup job, orphaned media |
| `HealthEndpointsTests`, `DatabaseTests` | Status pages and database connection |

Helper classes: `ApiFixture` (test server with configuration), `Totp` (computes one-time codes like an authenticator app), `TestImages`, `TestAudio` (test files are generated at runtime, no binary files in the repo).

## Unit tests (Web)

Vitest checks the logic without a browser: API client (CSRF, refresh on 401, error objects), wizard state of the upload wizard, viewer (zoom), audio player, profile and work helpers, collections, display preferences, theme, device detection and the design tokens (`tokens.test.ts` reads `tokens.css` and checks the contrast ratios of the color pairs).

## E2E tests (Playwright)

Each test creates its own account, confirms it through the mail file and signs in. Quick preparation goes through the API (`apiPost`, `apiUploadImage`); the function under test is operated through the UI.

| File | Topics |
|---|---|
| `home`, `discover` | The start page is Discover, status page, color mode; filter by medium (including the scroll arrows of the medium row), year and search, sorting, empty states, filters through the address |
| `auth` | Register, confirm, sign in, forgot password |
| `profile` | Edit the profile, avatar, banner, public page |
| `works`, `wizard`, `audio` | Create, change, delete works; upload wizard in four steps; audio player |
| `collections` | Collections, series, highlights |
| `social` | Favorites and follows |
| `conversations` | Comments, reports, inquiry form, sharing |
| `privacy` | Studio overview, data export, delete account, **set up MFA and ask for it at login** |
| `preferences` | Display preferences (light, dark, text, motion) |

**Accessibility:** the most important pages are additionally checked with axe in the light and the dark design. The test fails on any violation.

## Screenshots

The images below come from the running system. They are generated by a separate script that is not part of the E2E suite:

```powershell
cd C:\Athena\web
$env:E2E_BROWSER_CHANNEL = "msedge"
npm run docs:screenshots
```

The script (`web/e2e-docs/screenshots.spec.ts`) creates a test account for the fictitious artist Lena Hartmann (`@lena-hartmann`) with four works and saves the images to `docs/screenshots/`. Afterwards clean up the test accounts as above.

### Start page and sign-in

![Start page](screenshots/home.png)

![Sign-in and registration](screenshots/login.png)

Tested in `home.spec.ts` and `auth.spec.ts`. The login form shows the field "Authentication code" only when the account has two-step verification (`privacy.spec.ts`).

### Discover and profile

![Discover](screenshots/discover.png)

![Public profile with works](screenshots/profile.png)

Tested in `discover.spec.ts` and `profile.spec.ts`.

### Studio

![Studio overview](screenshots/studio-overview.png)

![My works](screenshots/studio-works.png)

![Upload wizard](screenshots/upload-wizard.png)

![Inbox](screenshots/studio-inbox.png)

Tested in `privacy.spec.ts` (overview, note about no tracking), `works.spec.ts`, `wizard.spec.ts` and `conversations.spec.ts`.

### Account

![Account with two-step verification, data export and delete account](screenshots/account.png)

Tested in `auth.spec.ts` and `privacy.spec.ts`: change password and email, sessions, MFA, download of the data and the files, delete account with password and confirmation.

### Display preferences

![Display preferences](screenshots/preferences.png)

Tested in `preferences.spec.ts`.

## Test report and dashboard

```powershell
cd C:\Athena\web
$env:E2E_BROWSER_CHANNEL = "msedge"
npm run test:report              # API, Vitest and E2E (API on 8081 and Nuxt on 3100 must run)
npm run test:report -- --no-e2e  # without the browser tests
npm run test:open                # shows the report in the browser
```

The run writes raw results to `allure-results/` and the report to `allure-report/` (repository root, not committed). `athena-dashboard.html` shows the testing pyramid, durations, the trend over the last runs, the slowest tests, coverage of `web/app/utils`, npm audit and NuGet vulnerabilities; the pages Tests, Coverage and Runs hold the details. `allure-history.jsonl` keeps the earlier runs for the trend.

In CI (`.github/workflows/ci.yml`) every test job uploads its Allure results; the job `allure` merges them, builds the report and the dashboard, and the job `pages` publishes them on <https://trancemeli.github.io/Athena/> after every push to `main` (the Allure report under `report/`). The trend comes from the `allure-history.jsonl` of the published site. Failed API tests also show up as annotations on the CI run. The API tests are built into a temporary folder, so a running dev API does not get in the way. `dotnet test` writes TRX files, and `web/scripts/trx-to-allure.mjs` turns them into Allure results, so the test projects need no Allure package.
