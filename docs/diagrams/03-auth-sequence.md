# Sign-in, session and token renewal

Status Phase 1. Two HttpOnly cookies: `athena_at` (JWT, 15 minutes) and `athena_rt` (opaque refresh token, stored only as a hash in the database). Each session is a token family (`family_id`) and lasts at most 90 days from `session_started_at`. With two-step verification switched on, the sign-in also needs a code, see [11-mfa-and-audit.md](11-mfa-and-audit.md).

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant W as Browser (Nuxt)
    participant A as API
    participant D as PostgreSQL

    U->>W: Enter email and password
    W->>A: POST /api/auth/login (Origin and X-XSRF-TOKEN)
    A->>A: Rate limit, origin list, check the password
    A->>D: New family, store the refresh token as a hash
    A-->>W: Set-Cookie athena_at (15 min) and athena_rt (HttpOnly, SameSite)
    Note over W,A: The browser sends the cookies with every request.

    W->>A: GET /api/me (athena_at)
    A->>D: Is the session still active? (not revoked)
    A-->>W: 200 with user data

    Note over W,A: The JWT has expired.
    W->>A: GET /api/me/works
    A-->>W: 401
    W->>A: POST /api/auth/refresh (athena_rt)
    A->>D: Look up the token by hash
    alt Token valid and not used yet
        A->>D: Mark as used, create a successor in the same family
        A-->>W: New cookies athena_at and athena_rt
        W->>A: Repeat the original request
        A-->>W: 200
    else Token was used recently (grace period 10 s)
        A-->>W: New cookies without revocation, e.g. with two tabs at once
    else Token was presented again later (reuse)
        A->>D: Revoke the whole family
        A-->>W: 401, delete cookies, sign in again
    else Session older than 90 days or revoked
        A-->>W: 401, sign in again
    end

    U->>W: Sign out or end a session in the account overview
    W->>A: POST /api/auth/logout
    A->>D: Revoke the family
    A-->>W: Delete cookies
```

Protective measures at a glance:

- Writing requests need the header `X-XSRF-TOKEN` and an allowed `Origin`.
- The session is checked against the database on every request. An ended session therefore takes effect immediately, not only after the JWT expires.
- Changing the password, changing the email and changing a role renew the security stamp and end the other sessions.
- Sign-in, registration, password reset and refresh are rate limited.
