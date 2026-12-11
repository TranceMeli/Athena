# Viewing a work

Four routes lead to a work: the public address, the friend link of the work, the friend link of a collection, and the owner themselves in studio preview mode. The public page is rendered on the server (SSR) and delivers Open Graph data.

```mermaid
sequenceDiagram
    autonumber
    actor B as Visitor
    participant N as Nuxt (SSR)
    participant A as API
    participant D as PostgreSQL

    B->>N: GET /@name/slug
    N->>A: GET /api/profiles/name/works/slug
    A->>D: Load the work (not deleted, profile matches)
    A->>A: Check visibility, publish_at against the clock
    alt Public or date reached
        A->>D: Load images, audio, series and neighbors
        A-->>N: 200 with work, series (position, previous, next)
        N-->>B: HTML with Open Graph tags
        B->>A: Images and audio via /api/media (range requests for audio)
    else Private, draft without a date, or deleted
        A-->>N: 404 (the owner sees their work through the studio route)
        N-->>B: 404 page, nothing reveals that the work exists
    end

    B->>N: GET /s/TOKEN (friend link of a work)
    N->>A: GET /api/shared/TOKEN
    A->>D: Look up the SHA-256 of the token, check expiry and revocation
    alt Link valid
        A-->>N: 200 with the work
        N-->>B: HTML with noindex and no referrer
    else Unknown, revoked or expired
        A-->>N: 404
        N-->>B: 404 page
    end

    B->>N: GET /sc/TOKEN/slug (friend link of a collection)
    N->>A: GET /api/shared/collections/TOKEN/works/slug
    A->>D: Check the link, the work must be in the collection
    A-->>N: 200 also for a private work (never drafts)
    N-->>B: HTML with noindex
```

Characteristics:

- The slug segment `c` is reserved: `/@name/c/slug` is a collection or series, everything else is a work.
- Missing and disallowed works give the same answer (404), so visibility cannot be guessed.
- Only the hash of the friend link is stored in the database. The owner sees the plain text exactly once, when it is created.
- Below the work, comments (`/api/profiles/{username}/works/{slug}/comments`) and the inquiry form load only in the browser. Neither appears through a friend link.
