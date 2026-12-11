# Deleting an account and cleanup

Users delete their account themselves under `/account`. Files go first, then the account; everything else disappears through foreign keys (cascade). Comments on other people's pages stay without a name (`author_user_id` becomes empty).

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant W as Account page
    participant A as API (Identity)
    participant M as Media module
    participant D as PostgreSQL

    U->>W: Enter password, tick the confirmation
    W->>A: DELETE /api/me/account (password)
    A->>A: Check the password (wrong: 400, nothing happens)
    A->>M: Delete all media of the profile (IMediaCleanup)
    M->>D: Remove entries
    M->>M: Delete files from disk
    A->>D: Delete the account
    Note over D: Cascade: profile, works, collections, links,<br/>favorites, follows, sessions, own inquiries.<br/>Comments on other people's pages: the author becomes empty.
    A-->>W: 204, delete cookies
    A-)U: Mail: account deleted
    W-->>U: Page "Your account was deleted"
```

The nightly cleanup (`DeletedWorksPurger`, daily and shortly after startup) also removes:

```mermaid
flowchart LR
    Job["Cleanup job (daily)"]
    W1["Works and collections with deleted_at older than 30 days"]
    W2["Empty drafts 'Untitled work' without content, older than 30 days"]
    F["Media files of these works"]
    W3["Media that belongs to nothing (no avatar, banner, work image, audio), older than 1 day"]

    Job --> W1
    Job --> W2
    Job --> W3
    W3 --> F
    W1 --> F
```

The periods are set in `Athena:Retention` (`DeletedDays`, `AbandonedDraftDays`).
