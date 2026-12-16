# Build phases and privacy plan

Status: 2026-11-30 (updated through 2026-12-11). This document is the shared plan for ATHENA: phases with their status, and privacy as a cross-cutting topic, derived from the checklist "GDPR-compliant web applications". It is a working basis and not legal advice. Legal texts (privacy policy, imprint, terms of use) should be reviewed legally before launch.

The architecture decisions are in the concept description, the diagrams in [diagrams/](diagrams/).

## 1. Phase overview

Privacy tasks are marked in **bold** and explained in section 2.

| Phase | Content | Status |
|---|---|---|
| 0 Foundation | Repo, API skeleton, Nuxt, tokens, CI, local environment | done |
| 1 Identity | Registration, email confirmation, login (JWT cookies), CSRF, refresh rotation, sessions, change password and email, roles, frontend | done |
| 1.8 English only | UI, API messages and system mails in English, English addresses (`/login`, `/account`, `/forgot-password` …), stable error codes instead of texts, no language cookie. More languages later (section 7) | done |
| 2 Profile | Edit profile (banner, image, bio, links), disciplines, public profile page via SSR. **Footer with mandatory links and imprint placeholder (`/imprint`), start the record of processing activities, check password hash iterations** | done |
| 3 Works and media | Works with images (up to 10, cover, order, image description), metadata (discipline, year, material, tags), visibility Draft/Public/Private, publish date, friend link with expiry and revocation, studio and public work page. **Strip EXIF and GPS data from uploads, record the media storage as a processor** | done |
| 3b Gallery and work pages from the mockup | Discover as the start page (grid without cropping, filter by discipline, search, year, sorting, "Load more"), work page with zoom viewer (keys, double click, two-finger zoom, fullscreen), license and dimensions, image descriptions with a hint for missing texts, display preferences (color mode, reduced motion, text size, contrast). Mockups: Discover (without collections, topics and extended filters), Work Image, Mobile-Image (the viewer is responsive), Preferences | done |
| 3c Audio | Audio works: upload of MP3 and WAV (up to 100 MB) with content verification and **removal of all tags and metadata**, genre, credits, transcript, accessible player (keyboard, seek slider with time announcement, ±10 s, volume, speed), mini player while browsing, preview on Discover and profile, delivery with range requests. Mockups: Work Music, Mobile with mini player | done |
| 3d Upload wizard | Four steps (medium, files, details, visibility) under `/studio/works/new`, draft after step 1 (leave and resume at any time), templates per medium, multi-upload with status per file and overall bar, order by dragging or buttons, image descriptions, license, preview and checklist (required and recommended), "Link only" with expiry. Mockups: Upload, Upload-Files, Upload-Publish | done |
| 4 Collections and projects | Collections and series (order, visibility with date, friend link), series navigation "Previous and Next" on the works, highlights (up to three) on the profile, favorites and follows (private, no counters), "Favorites" page with news from followed artists. Mockups: Collection, Project, Profile (highlights, series) | done |
| 5 Comments and contact | Profile and work comments, replies, moderation, reporting, inquiry form, sharing and embedding. **No IP storage, anonymization on account deletion, reporting procedure.** Mockup: Work (Image) lower part, Studio comments and inquiries. Built: comments, moderation, reports, inquiries, sharing; **embedding deliberately later** | done |
| 6 Studio wrap-up | Dashboard with statistics without tracking, delete account, data export. **Deletion concept with automatic cleanup jobs, access and export, MFA for admin accounts, log of security-relevant events.** Mockup: Studio-Stats. **Built:** overview, delete account, data export, cleanup job. Also: MFA (TOTP) required for admin endpoints, security log, storage limit per profile, ZIP export of the files. Also: nightly cleanup of media that belongs to nothing (after aborted uploads, with a one-day grace period) | done |
| 7 Discover (extended) | Extended filters (style, topic, color, mood, availability), curated collections, topic pages, new works. **No trackers, no personalized analysis.** Mockup: Discover (More filters, Curated collections) | planned |
| 7b Notifications | Bell in the header with a list in the account: new comments, replies, inquiries and follows, mark as read, can be switched off per kind. No counters about other users, no analysis of behavior, email only by own choice. Mockup: header with bell (mockups from the concept). Decision of 2026-12-08: **there is no marketplace for now.** Decision of 2026-12-11: the discipline "Architecture" is hidden for now (architectural photography belongs to Photography) | planned |
| 8 Deployment readiness | Production configuration, backups, monitoring, audits. **Check TLS, DPA, final legal texts, consent decision, restore test, incident process, security review, data protection impact assessment** | planned |
| later: more languages | German version (switcher, `/de/...`, mail templates per language, legal texts), see section 7 | open |

## 2. Privacy cross-cutting topic

Status: **fulfilled**, **partial**, **open** (relating to today's code).

### 2.1 Controller and service providers (checklist 1)

| Requirement | Status | Plan |
|---|---|---|
| Determine the controller | **fulfilled (fictional)** | Decided: ArtHeart GmbH, Karlsruhe, a fictitious company for local development. The data lives in `web/app/utils/operator.ts` and must be replaced before a real launch. |
| Record processors | open | See section 4. The list grows with the hosting decisions. |
| DPA with every service provider | open | Conclude before going live (host, email service, object storage, backup target). Phase 8. |
| Check transfers to third countries | open | Especially for US providers (e.g. Cloudflare R2). Document standard contractual clauses or prefer an EU provider. Phase 8. |
| Record of processing activities (Art. 30) | partial | Draft in `docs/privacy/records-of-processing.md`, extended with every phase. |

### 2.2 Data minimization and purpose limitation (checklist 2)

| Requirement | Status | Plan |
|---|---|---|
| No mandatory fields without a purpose | fulfilled | Registration asks only for artist name, username, email, password and consent. Check the purpose for every new field. |
| No unnecessary storage of IP, location, device ID | fulfilled | The IP is used only transiently in memory for rate limiting. Per session only the user agent is stored (for the device list). |
| Separate and limit server logs | open | Define log contents and retention (e.g. 14 to 30 days, no passwords, tokens or mail contents). Phase 8. |
| Deletion periods per data category, automated | partly built | Proposal in section 5. Cleanup jobs in Phase 6 (built for deleted works, abandoned drafts, orphaned media and the security log). |
| Pseudonymization, encryption | partial | Passwords and refresh tokens are stored only as hashes, friend links too. Encryption at rest through the host (Phase 8). |
| Need-to-know access | fulfilled | Owner checks and roles are implemented, visibility is enforced centrally (Phase 3). |
| Strip EXIF/GPS from uploaded images | fulfilled | Implemented for profile images (Phase 2): images are re-encoded, the original is not stored. Also applies to work images (Phase 3). |

### 2.3 Legal bases (checklist 3)

| Function | Legal basis | Note |
|---|---|---|
| Registration, login, account, publishing works and profile | Contract (Art. 6(1)(b)) | Usage contract between platform and artist |
| Writing comments | Contract or legitimate interest | Describe in the privacy policy who sees comments |
| Security, rate limiting, abuse protection | Legitimate interest (Art. 6(1)(f)) | Document the balancing of interests briefly |
| System mails (confirmation, password) | Contract | No advertising in system mails |
| Newsletter, statistics, marketing | Consent | Currently **not planned**. If it comes later: opt-in, provable, revocable. |

### 2.4 Information duties (checklist 4)

| Requirement | Status | Plan |
|---|---|---|
| Privacy policy with all mandatory information | **drafted** (`/privacy`, English, fictional operator; needs legal review before a real launch) | Contents are in checklist section 4. Draft in Phase 8, but create the outline already in Phase 2. |
| Notice at registration | partial | A link to the privacy policy is in the form. Also state briefly that profile and works are **public**. |
| Notice of the right to complain, rights, retention period | open | Part of the privacy policy. |

### 2.5 Cookies, local storage and consent (checklist 5)

Current accesses to the end device (all technically necessary or requested by the user, hence without consent under § 25(2) TDDDG):

| Entry | Kind | Purpose | Assessment |
|---|---|---|---|
| `athena_at` (or `__Host-athena_at`) | Cookie, HttpOnly | Sign-in | necessary |
| `athena_rt` (or `__Secure-athena_rt`) | Cookie, HttpOnly | Renew the session | necessary |
| `athena_csrf` | Cookie, HttpOnly | CSRF protection | necessary |
| `athena-theme` | localStorage | Chosen color mode | function requested by the user |
| `athena-prefs` | localStorage | Display preferences (reduced motion, text size, more contrast) | function requested by the user, stays in the browser |
| `athena-session-hint` | localStorage | "was signed in" (saves requests) | necessary, contains no secret |
| `i18n_redirected` | Cookie | Language choice of the i18n module | **removed** (Phase 1.8): no language detection through a cookie, the language will be part of the address in future |

Further points:

- **No third-party integrations**: fonts are self-hosted, there is no analytics, no tracking, no advertising. As long as that stays so, **no cookie banner is needed**.
- Rule for the future: every new integration (analytics, embedded videos, external fonts, maps) needs an assessment first. Load external media (YouTube, SoundCloud embeds for external links) only after a click.
- If services requiring consent come after all: equal buttons "Accept all", "Reject all", "Settings", a permanent link to the settings, consent log (time, version, choice).

### 2.6 Technical security (checklist 6, Art. 32)

| Requirement | Status | Plan |
|---|---|---|
| TLS everywhere | open | Production with HTTPS, HSTS; cookie prefixes `__Host-`/`__Secure-` are prepared (`COOKIE_SECURE`). Phase 8. |
| Secure password storage | partial | Identity stores salted PBKDF2 hashes (default 100,000 iterations). Check the iteration count against current recommendations (OWASP) and raise it if needed or switch to Argon2id. Phase 2. |
| MFA for admin accounts (and optionally users) | done | TOTP through Identity with 10 recovery codes. Admin endpoints require active MFA, optional for users (account page). |
| Roles and minimal rights | fulfilled | Roles `User`/`Admin`, owner checks. |
| Input validation, XSS, CSRF | fulfilled/partial | Validation, CSRF protection and cookie attributes are implemented, comments are rendered as text only (Phase 5). Content Security Policy in Phase 8. |
| Secure sessions, short lifetimes | fulfilled | Access token 15 minutes, refresh rotation, revocation takes effect immediately, maximum duration 90 days. |
| Updates, dependency scans, pentest | partial | CI lists known vulnerabilities. Regular rhythm and security review (ASVS list) in Phase 8. |
| Backups, restore test | open | Phase 8, including the retention period (see deletion concept). |
| Log of security-relevant events | done | Table audit_events (password/email changed, MFA on/off, account deleted, report handled), 365 days retention, admins only under /admin/audit. Before that: reused refresh tokens are logged. No unnecessary personal data. Phase 6. |
| Incident response (report within 72 hours) | open | Short process as a document, contact route to the supervisory authority. Phase 8. |
| Data protection impact assessment (Art. 35) | open | Document the assessment. For a platform without profiling, tracking or sensitive data probably not required, but the reasoning belongs in the document anyway. Phase 8. |

### 2.7 Data subject rights (checklist 7)

| Right | Status | Plan |
|---|---|---|
| Access and data portability | done | JSON export of all own data in the account (profile, works, collections, comments, sessions) plus a ZIP download of the media (Phase 6). |
| Rectification | partial | Email and password can be changed. Profile in Phase 2, works in Phase 3 (edit, delete). |
| Erasure | done | "Delete account" with re-entry of the password: account, profile, works, collections, media (including object storage) are deleted, comments on other people's pages are anonymized ("Deleted user"). Backups expire after the defined period (Phase 8). Phase 6. |
| Objection and withdrawal | fulfilled (currently moot) | There is no consent-based processing. Contact route in the privacy policy. |
| Right to complain | open | Notice in the privacy policy. |
| Identity verification without extra data | fulfilled | Requests go through the signed-in account or the confirmed email. |
| Response deadline (one month) | open | Define an internal contact point and process, Phase 8. |

### 2.8 Mandatory pages and documentation (checklist 8)

| Requirement | Status | Plan |
|---|---|---|
| Imprint (§ 5 DDG) | **drafted** | The page `/imprint` with the details of the fictitious operator ArtHeart GmbH and a footer with links to Imprint, Privacy and Terms on every page exist. Real details and legal review before launch. |
| Privacy policy | drafted | See 2.4. |
| Terms of use | open (placeholder) | Phase 8, together with rules for content, copyright, reporting procedure (DSA). |
| Permanent link to cookie/consent settings | not needed | Only needed if services requiring consent come later. |
| Version the DPA, TOMs, deletion concept, risk assessment | open | Stored under `docs/privacy/` in the repo (versioned documents, without secrets). |
| Update documentation on changes | open | Rule: pull requests that change data, services or cookies update `docs/privacy/`. |

## 3. Quick wins (small tasks, Phase 2)

1. Done in Phase 1.8: the cookie `i18n_redirected` is switched off.
2. Done in Phase 2: footer with links to Imprint, Privacy and Terms on every page, page `/imprint` as a placeholder.
3. Done in Phase 2: notice in the registration form that profile and works are public.
4. Check the password hash iterations (measure on the target system, goal: moderately below 0.5 s per login).
5. Done in Phase 2: `docs/privacy/records-of-processing.md` created (extended with every phase).

## 4. Service providers (processors), provisional

Nothing is decided yet, development is local. Every entry needs a DPA and a check of third-country transfers before going live.

| Purpose | Candidate | Open question |
|---|---|---|
| Hosting (server, database) | open | EU location, DPA |
| Object storage for media | Cloudflare R2 or another S3-compatible provider | Location, third-country transfer (R2) |
| Sending email | open | Prefer an EU provider, DPA |
| Backups | open | Encryption, retention |
| CI/code (GitHub) | GitHub | Contains no user data, no DPA for user data needed. No real data in tests or logs. |

## 5. Data categories and deletion periods (proposal for approval)

| Data | Purpose | Deletion period |
|---|---|---|
| Account (email, password hash, consent with time) | Sign-in | until the account is deleted |
| Unconfirmed accounts | Registration | automatically after 7 days |
| Profile, works, collections, media | Core function | until deleted by the user or on account deletion; works marked as deleted are removed for good after 30 days |
| Comments | Interaction | until deleted; anonymized when the author's account is deleted |
| Refresh tokens and sessions | Sign-in | expired and revoked ones after 30 days |
| Friend links | Sharing | until revoked or expired (set the default expiry in Phase 4) |
| Server logs | Security, troubleshooting | 14 to 30 days, without passwords, tokens and mail contents |
| Backups | Restore | e.g. 30 days rotation, deleted accounts expire that way |
| Reports (reporting content) | Moderation | after completion and a period (e.g. 6 months) |
| Security log | Security | 365 days |
| Media that belongs to nothing | Cleanup after aborted uploads | after 1 day |

## 6. Open privacy decisions

1. **Who is the operator?** Decided for local development: ArtHeart GmbH, Karlsruhe (fictitious). Real operator before a launch.
2. **Host and region**: target EU. Determines third-country questions and the DPA.
3. **Object storage**: R2 (US provider) or an EU alternative.
4. **Email service**: EU provider with a DPA.
5. **Admin MFA** mandatory (recommendation: yes; built, see 2.6).
6. **Confirm or change the retention periods** from section 5.
7. **Age limit**: from which age may users create an account (usually 16 years, otherwise parental consent)? Include in the terms of use.
8. **Legal review** of the final texts (privacy policy, imprint, terms of use) before going live.
9. **Language of the legal texts:** if users in Germany are addressed, the imprint and privacy policy should also exist in German, even with an English UI. Whether an English version is sufficient is clarified by the legal review. This determines the time of the German version.

## 7. Languages (status: English only)

Since Phase 1.8 the UI, API messages and system mails are exclusively English. More languages are prepared and will come later without changing existing English addresses.

**Already built this way today, so that languages later are only additional work:**

- All UI texts are keys in `web/i18n/locales/en.json`. New languages are added as another file.
- i18n is set to `prefix_except_default`: English lives under `/` (for example `/login`), a further language later under a prefix (`/de/login`). No language cookie, `detectBrowserLanguage` is off.
- Address names are English. Reserved usernames include `de` and `en`.
- Every error response of the API carries a stable `code` (`invalid_credentials`, `csrf_invalid`, `invalid_link`, `rate_limited` …). Clients never rely on the title.
- Disciplines and metadata fields use translation keys (`NameKey`, `LabelKey`).

**Rule for all further phases:** no text in the code without a translation key, no logic that depends on wording.

**Noted for the German version (recommendations):**

1. Language switcher in header and footer (a real button, `lang` attribute per language), `hreflang`, `<html lang>` and `og:locale` per language, links through `localePath`.
2. Error codes with parameters (for example minimum length) and translation in the frontend.
3. New column `users.preferred_locale`, system mails in the recipient's language (templates per language), language setting in the account.
4. Equality check of the translation files (same keys and placeholders), ESLint rule against hard-coded text, E2E runs in both languages.
5. Legal texts in both languages (see open decision 9).

## 8. Phase 3: status and decisions

Implemented (image works): module `Features/Works`, tables `creative_works`, `work_images`, `work_share_links`; endpoints under `/api/me/works`, `/api/profiles/{name}/works`, `/api/shared/{token}`; studio `/studio/works`, public pages `/@name/slug` and `/s/{token}`.

- **Visibility** is evaluated on every query (no background job): a work is public with `Public` or with `Draft` and a reached `publish_at`. A publish date exists only for drafts (CHECK constraint) and must be in the future.
- **Friend link:** 32 random bytes, only the SHA-256 hash in the database. The token is shown once on creation, a new link revokes the old one, optionally it expires after 1 to 365 days. Response with `no-store`, `X-Robots-Tag: noindex` and `Referrer-Policy: no-referrer`. View only, no comments.
- **Deleting** is soft (`deleted_at`), friend links are revoked in the process. Final removal after 30 days including the image files comes with the cleanup jobs (Phase 6).
- **Simplified metadata:** instead of fields defined per media type (decision E8 open) there are discipline, year, material or technique (free text) and tags. Audio additionally has genre and credits (3c); more media types with their own fields follow later.

Deliberate gaps, to be closed later:

1. **Image URLs are undiscoverable, but not access protected.** Images of private works are retrievable through their URL (unique id); whoever knows the URL sees the image. This becomes stricter with signed URLs when switching to object storage (Phase 8).
2. **Tokens in logs:** `/api/shared/{token}` and `/s/{token}` appear in request logs and proxy access logs. Before operation, mask the path in the log or pass the token in a header.
3. No rate limits on work and upload endpoints (Phase 8).
4. Media types with their own metadata fields (beyond audio).

## 9. Implementing the mockups

The mockups (15 artboards, canvas "ATHENA Mockups Art Platform") are the template for the UI. Each phase implements the related artboards and checks them as before (Playwright, axe in dark and light, Stylelint without hex values outside the tokens).

| Artboard | Phase |
|---|---|
| Discover (grid, filter) | 3b, extended filters and collections in 7 |
| Work: Image, Painting, Digital | 3b (viewer, metadata), process and timelapse later |
| Preferences, Mobile-Image | 3b |
| Work: Music, Mobile with mini player | 3c |
| Upload, Upload-Files, Upload-Publish | 3d |
| Collection, Project, Profile (highlights, series, follows) | 4 |
| Work bottom (share, embed, inquiry, comments) | 5 |
| Studio-Stats | 6 |

Rules for the implementation: colors only through tokens, never crop images (grid without fixed aspect ratios), text on images only with a scrim, all controls usable by keyboard, at least 44 px target size, nothing starts automatically, motion follows the system setting. Where a mockup shows sample data (statistics, prices), it stays a placeholder until the data is real.

Later design decisions: the palette "Plum on graphite" (dark and light, see `web/app/assets/styles/tokens.css`), the medium filter as a single row with edge arrows (like DeviantArt) on Discover, a medium icon on every tile (as a badge on tiles with a cover, as a large symbol on a gradient without one), a wide layout of up to 1800 px for gallery pages (Discover, profile, collection, favorites, studio lists) and a bigger Discover grid (minimum column width 400 px).

## 10. Phase 3b: status

Implemented: `GET /api/works` (public works of all artists, filters `discipline`, `year`, `q`, `sort`, paging with `offset` and `limit`, active accounts only, the search characters `%` and `_` are not wildcards), license (eight fixed identifiers) and dimensions on the work, Discover as the start page (filters are in the address and also work on the server side), grid without cropping, zoom viewer, page `/preferences`, system status under `/status`.

Deliberately open (comes with the phases named): curated collections and topics (4, 7), filters by style, color, mood and availability (7), search in tags and artist names (7), series navigation and process views (4).

## 11. Phase 3c: status

Implemented: works have a kind (`Image` or `Audio`, not changeable after creation). Audio works have genre, credits (one line per entry, "Role: Name"), transcript (plain text, up to 20,000 characters), an audio file and cover images. Endpoints: `POST` and `DELETE /api/me/works/{id}/audio`; the files live under `/api/media/profiles/<profile>/<asset>/audio.mp3|wav` and are delivered with range support (seeking forward and back).

- **Privacy:** MP3: ID3v2, ID3v1 and APE tags are not carried over, only the verified frames remain. WAV: only `fmt ` and `data` remain, all other chunks (LIST/INFO, bext, ID3) are dropped. The format is detected from the content, never from the file name. The duration is computed on upload.
- **Publishing:** an audio work can only become public once the file is uploaded. If the file is removed, a public work becomes a draft again.
- **Player:** a single audio element for the whole application, so playback continues in the mini player while navigating. Nothing starts by itself. The mini player appears only after a click on Play.

Deliberately open: waveform, track list with previous and next (comes with series in Phase 4), subtitles for video, media types with their own metadata fields beyond genre and credits, files of other formats (FLAC, OGG, AAC; would need re-encoding).

Known gaps: audio URLs of private works are not access protected, like image URLs (see section 8). Audio files take up a lot of storage; before operation define limits per user and cleanup rules (Phase 6 and 8; the limit per profile exists since Phase 6).

## 12. Phase 3d: status

The wizard lives under `/studio/works/new`; the progress is in the address (`?work=<id>&step=files|details|visibility`), a reload loses nothing. Editing existing works stays at `/studio/works/<id>`.

- **Draft after step 1:** it is first called "Untitled work". So that the address is not named that, the slug follows the title as long as the work was never public or scheduled (`has_been_public`, the migration sets it for existing public and scheduled works). After that the address stays stable.
- **Templates:** Photography, Painting, Digital art, Music and "Other work" preselect kind and discipline and determine the fields in the step "Details" (technique, dimensions, software, genre, credits, transcript).
- **Files:** several at once, one after the other. Status per file (Waiting, Uploading, Done, Error with reason), one progress bar overall. Failed files do not stop the others. The first image is the cover.
- **Checklist:** required are title, image (image work) or audio file (audio work). Recommended are image descriptions, transcript and a cover for audio works. The status is always shown as text, never only as color.
- **Visibility:** Draft (with date), Public, Link only (technically private plus a friend link, validity selectable) and Private.

Deliberately open: watermarks and "allow downloads" (need their own image processing and rights questions), series and "each file its own work" (Phase 4), comment and inquiry switches (Phase 5), progress in bytes (the upload runs through `fetch`; the progress is shown per file), pasting from the clipboard. Abandoned drafts ("Untitled work") pile up; cleanup came with the deletion rules in Phase 6.

## 13. Phase 4: status and decisions

- **Collection and series** are the same table (`work_collections`, kind `Collection` or `Series`). A collection is a free selection (a work can be in many). A series is a fixed sequence: a work belongs to at most one series, its works show "Previous" and "Next" (only public works count). Both live under `/@name/c/<slug>`; that is why the work slug `c` is reserved.
- **Visibility:** as with works (Draft with date, Public, Private). Visitors see only the public works in it, empty collections do not appear in lists.
- **Friend link for collections** (decision for "set the default expiry"): same technique as for works (hash, shown once, expiry 1 to 365 days, revocable, `noindex`, no referrer). The link shows the collection **with its private works** (not drafts) and opens each work under `/sc/<token>/<slug>`. Whoever shares a collection deliberately shares the private works in it; the studio says so.
- **Highlights:** up to three works per profile (`featured_order` 1 to 3, unique per profile), can be switched on and off in the work editor, shown first on the profile.
- **Favorites and follows** are private: only the user sees their lists, artists do not learn who saved their work or follows them, and there are no counters. Only public works and collections can be saved. The page `/favorites` queries the public list with `ids` and `authors`; anything that is no longer public drops out silently. Limit: 500 favorites and 500 followed artists per user.

Deliberately open: curating collections of other artists (curator accounts and editorial collections on Discover), project pages with freely placed text blocks between the works, notifications about new works (planned as Phase 7b), choosing the cover of a collection freely (it is the first work with an image).

## 14. Phase 5: status and decisions

- **Comments** exist on profiles and works (table `comments`; `profile_id` is always the profile that owns the target, `work_id` is empty for profile comments). Signed-in users may write (the email is already confirmed at login), anyone may read. Replies go **one level** deep. Text: text only, 1 to 2000 characters, no IP storage. Limit: 10 comments per minute and user. Nobody comments through a friend link (the pages do not show the area).
- **The artist** switches comments on or off in the profile (`comments_enabled`), hides individual ones (then only they see them), or deletes them. The author edits (marker "edited") and deletes their own. Deleted means: text gone. A deleted top-level comment stays as a placeholder only while it has visible replies.
- **Inbox** (`/studio/inbox`): new comments (your own never count as new) and inquiries with a "new" marker; opening the page marks the comments as seen.
- **Reporting:** every signed-in user can report a visible comment of someone else (one reason up to 500 characters, once per user). The admin sees the open reports under `/admin/reports` and decides: hide, delete or dismiss. The first admin is still assigned by hand (open since Phase 1).
- **Inquiries** (`inquiries`): visitors without an account write kind (purchase, commission, collaboration, other), name, email and message, optionally referring to a public work. The message goes by mail to the artist's account address and is in the inbox. Only the artist sees the sender address. Protection: honeypot field (bots seem to succeed, nothing is stored), 5 inquiries per 10 minutes and IP. A mail failure does not lose the inquiry.
- **Sharing:** button on profile and work; on a phone it opens the share menu, otherwise the public link is copied. Private items are never shared here; the friend link in the studio exists for that.
- **Embedding (iframe) is not built.** It needs its own embed page and relaxed header rules (frame-ancestors) and comes when someone needs it.
- The limits are configurable: `Athena:RateLimits:CommentsPerMinute` and `InquiriesPer10Minutes`. Rate limiting now runs after authentication so that the comment limit per user applies.

Deliberately open: notifying the artist by mail about new comments (planned as Phase 7b), edit window, blocking users, anonymizing comments on account deletion (done in Phase 6).

## 15. Phase 6: status and decisions

- **Studio overview** (`/studio`): numbers about your own content (works by status, collections, new comments and inquiries, storage use). Deliberately **no** visits, views or favorite counters: ATHENA has no tracking, and favorites are private. The page says so too.
- **Delete account** (`DELETE /api/me/account`, page `/account`): password and confirmation required. First all media files of the profile are deleted, then the account; profile, works, collections, favorites, follows, sessions and received inquiries go by cascade. **Comments on other people's pages stay anonymized** (`author_user_id` becomes empty, shown as "Deleted user"). A mail confirms the deletion. Backups expire after the period defined later (Phase 8).
- **Data export** (`GET /api/me/export`): one JSON file with account, sessions (without tokens), profile, works with file addresses, collections, favorites, follows, own comments and received inquiries. The modules deliver their sections through the contract `IUserDataSource`. Password hashes are never included. The media files themselves come as a ZIP (`GET /api/me/export/media`, contract `IMediaArchive`).
- **Cleanup job** (`DeletedWorksPurger`, once a day and two minutes after startup): works and collections marked as deleted disappear for good after 30 days with their files; empty, abandoned drafts "Untitled work" without images, audio and description after 30 days; **media that belongs to nothing** (no avatar, banner, work image or audio, for example after an aborted upload) after one day (`IMediaCleanup.DeleteUnreferencedAsync`). Periods: `Athena:Retention:DeletedDays` and `AbandonedDraftDays`. The security log has its own job (`AuditPurgeService`, 365 days).
- **MFA (TOTP)** with 10 recovery codes: optional for everyone, required for admin endpoints (`AdminMfaRequirement`). See [diagrams/11-mfa-and-audit.md](diagrams/11-mfa-and-audit.md).
- **Security log** (`audit_events`): event name, time, account id and a short note, no IP and no email. Page `/admin/audit` for admins.
- **Storage limit per profile** (`Athena:Storage:MaxBytesPerProfile`, default 2 GB): uploads beyond it are rejected with the code `storage_limit_reached`.
- New contracts: `IMediaCleanup` (delete media, usage, unused media), `IUserDataSource` (export section), `IMediaArchive` (ZIP of the files), `IAuditLog` (record an event). New endpoints: `GET /api/me/media/usage`, `GET /api/me/export/media`, `/api/me/mfa/*`, `GET /api/admin/audit`.
