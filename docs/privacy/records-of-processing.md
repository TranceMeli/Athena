# Record of processing activities (draft)

Status: Phase 6. Living document under Art. 30 GDPR, extended with every phase. It is a working basis and not legal advice. The controller is ArtHeart GmbH, Karlsruhe, a fictitious company for local development (see `web/app/utils/operator.ts`; real details and legal review are needed before a launch).

Rule: pull requests that change data, services or cookies update this document.

## 1. Account and sign-in

| Field | Content |
|---|---|
| Purpose | Registration, sign-in, account security |
| Legal basis | Contract (Art. 6(1)(b)); security measures: legitimate interest (point f) |
| Data subjects | Users of the platform |
| Data categories | Email address, password hash, time of consent to the terms, sign-in and lockout counters, roles; optionally the secret key of the authenticator app and hashed recovery codes (two-step verification) |
| Sessions | Hash of the refresh token, start and last use of the session, user agent (for the device list). No IP address stored. |
| Recipients | Host (processor, open), email service for system mails (open) |
| Retention | until the account is deleted; unconfirmed accounts after 7 days (planned), expired sessions after 30 days (planned) |
| Technical measures | Password hashing (PBKDF2), HttpOnly cookies, CSRF protection, rate limiting, lockout after failed attempts, optional TOTP (required for admins) |

## 2. Public artist profile

| Field | Content |
|---|---|
| Purpose | Presenting the creative identity (core function of the platform) |
| Legal basis | Contract (Art. 6(1)(b)) |
| Data subjects | Artists |
| Data categories | Artist name, username, bio (free text), disciplines, external links, profile image, banner, setting "Allow comments" |
| Visibility | public once the email address is confirmed. The email address is never shown. |
| Recipients | all visitors, search engines (public page) |
| Retention | until the account is deleted or changed by the user |
| Note | Users decide for themselves what they publish in bio and links. The registration form says that the profile is public. |

## 3. Uploaded images (avatar, banner)

| Field | Content |
|---|---|
| Purpose | Display on the profile |
| Legal basis | Contract (Art. 6(1)(b)) |
| Data minimization | The original is not stored. Images are re-encoded (WebP): **EXIF, GPS and camera data are removed**. |
| Storage location | local in development; later object storage (processor, open) |
| Retention | until replaced or removed by the user, at the latest with the account deletion. The files are removed when the account is deleted (Phase 6). |

## 3a. Works (Phase 3)

| Field | Content |
|---|---|
| Purpose | Presenting the works (core function of the platform) |
| Legal basis | Contract (Art. 6(1)(b)) |
| Data categories | Title, description, discipline, year, material, tags, images with image descriptions, visibility, publish date |
| Data minimization | Images are re-encoded, EXIF, GPS and camera data are lost, the original is not stored |
| Visibility | Public: all visitors and search engines. Draft and Private: only the owner. |
| Friend link | Random token, stored only as a hash, revocable, optionally time-limited, not indexable, no referrer. Whoever knows the link can view the work. |
| License and dimensions | Information from the artist about the work, publicly visible with the work |
| Retention | until deleted by the user (soft delete, final after 30 days by the cleanup job) or until the account is deleted |
| Open | Image URLs of private works are not access protected (see build-phases.md, section 8). Tokens appear in access logs. |

## 3b. Audio (Phase 3c)

| Field | Content |
|---|---|
| Purpose | Presenting music and sound works |
| Legal basis | Contract (Art. 6(1)(b)) |
| Data categories | Audio file, duration, genre, credits (names of contributors as free text), transcript |
| Data minimization | Tags and metadata of the file (name, software, place, comments, embedded images) are removed on upload. The artist names the credits themselves. |
| Recipients | as with works: all visitors for public works, people with a friend link for private ones |
| Retention | as with works; when removed or replaced, the file is deleted immediately |
| Note | The player stores nothing on the device and sends no playback data. There are no play statistics, because there is no tracking. |

## 3c. Collections, series, favorites and follows (Phase 4)

| Field | Content |
|---|---|
| Purpose | Arranging and presenting works (collections, series, highlights); letting users save works and artists for themselves |
| Legal basis | Collections, series, highlights: contract (Art. 6(1)(b)). Favorites and follows: contract (function for the user) |
| Data categories | Title and description of the collection, assignment and order of the works; per favorite and follow: account, target and time |
| Visibility | Collections like works (public, private, via friend link). Only the user sees their own favorites and follows; they are never passed to artists or third parties, there are no counters and no analysis. |
| Friend link | Token only as a hash, revocable, optionally time-limited. Also shows private works of the collection. |
| Retention | until deleted by the user; favorites and follows disappear with the account; collections with the profile (soft delete, cleanup job) |

## 3d. Comments, reports and inquiries (Phase 5)

| Field | Content |
|---|---|
| Purpose | Exchange between users and artists (comments); protection against abuse (reports); contact for purchase, commission or collaboration (inquiries) |
| Legal basis | Comments and reports: contract (Art. 6(1)(b)) and legitimate interest in moderation (point f). Inquiries: measure at the request of the data subject (point b), the sender is not a user |
| Data categories | Comment: author (account), text, time, target, status; no IP address. Report: reporter (account), reason. Inquiry: name, email address, message, kind, time |
| Recipients | Comments: publicly visible (unless hidden). Inquiries: only the artist (in the inbox and by mail). Reports: admin |
| Retention | Comments and reports until deleted or until the account or profile is deleted. Inquiries until the artist deletes them or their profile disappears. |
| Protection | Rate limiting (comments per user, inquiries per IP; the IP is counted only in memory for this), honeypot against bots, plain text (no HTML) |

## 3e. Access, export, deletion and cleanup (Phase 6)

| Field | Content |
|---|---|
| Purpose | Access and data portability (Art. 15 and 20), erasure (Art. 17), data minimization through cleanup |
| Export | JSON file with all own data, only for the signed-in user, without password hashes and tokens; the media files as a ZIP download |
| Deletion | At the request of the user, with the password. Account, profile, works, collections, files, favorites, follows, sessions and received inquiries are removed immediately. Comments on other people's pages stay without a name (anonymized, no longer personal data) |
| Cleanup | Works and collections marked as deleted are removed for good after 30 days; empty, abandoned drafts after 30 days; media that belongs to nothing (for example after an aborted upload) after 1 day |
| Numbers in the studio | Only numbers about your own content. No visits, views or favorites are counted or analyzed |

## 3f. Security log (Phase 6)

| Field | Content |
|---|---|
| Purpose | Traceability of security-relevant events (Art. 32) |
| Legal basis | Legitimate interest in the security of the platform (Art. 6(1)(f)) |
| Data categories | Event name (password or email changed, two-step verification on or off, account deleted, report handled), time, account id, short note. No IP address, no email address. |
| Recipients | Admins (page `/admin/audit`) |
| Retention | 365 days (`Athena:Retention:AuditDays`), then the cleanup job deletes the entries. After the account is deleted only the plain account id remains until then. |

## 4. System mails

| Field | Content |
|---|---|
| Purpose | Email confirmation, password reset, security notifications, notice to the artist about a new inquiry (contains name, address and text of the sender) |
| Legal basis | Contract (Art. 6(1)(b)) |
| Data categories | Email address, artist name (in the salutation), one-time links |
| Recipients | Email service (processor, open). In development only files on the own machine. |
| Retention | at the provider according to its rules (check the DPA), links valid for 24 hours |

## 5. Access to the end device (cookies, local storage)

See [../build-phases.md](../build-phases.md), section 2.5. All current entries are technically necessary or requested by the user (no consent banner needed). New in Phase 3b: `athena-prefs` (display preferences), only in the browser, never sent to the server. The search on Discover stores no search terms and does no personalized analysis.

## 6. Not yet recorded (comes with the phases)

- Server logs and backups (Phase 8)
