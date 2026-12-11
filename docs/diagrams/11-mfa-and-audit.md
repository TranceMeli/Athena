# Two-step verification and security log

Status Phase 6. Two-step verification (TOTP, authenticator app) is optional for all users and required for admin endpoints. The security log stores only the event name, time, account id and a short note, no IP and no email address.

## Setting up

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant W as Browser (account page)
    participant A as API (MfaEndpoints)
    participant I as ASP.NET Identity
    participant L as Security log

    U->>W: "Set up two-step verification"
    W->>A: POST /api/me/mfa/setup
    A->>I: Generate a new authenticator key
    A-->>W: Key (in groups of four) and otpauth address
    U->>U: Enter the key in the authenticator app
    U->>W: Enter the 6-digit code
    W->>A: POST /api/me/mfa/enable (code)
    A->>I: Verify the code (30 s, SHA-1)
    alt Code is correct
        A->>I: Switch two-step on, generate 10 recovery codes
        A->>L: mfa_enabled
        A-->>W: 200 with recovery codes (visible once)
    else Code is wrong
        A-->>W: 400 invalid_mfa_code
    end
```

## Signing in with two-step verification

```mermaid
sequenceDiagram
    autonumber
    actor U as User
    participant W as Browser (sign-in page)
    participant A as API (login)
    participant I as ASP.NET Identity

    U->>W: Email and password
    W->>A: POST /api/auth/login
    A->>I: Account locked? Check the password
    alt Password wrong or account locked
        A-->>W: 401 (same answer for both)
    else Password right and two-step off
        A-->>W: 200, set cookies
    else Password right and two-step on, no code
        A-->>W: 401 mfa_required
        W->>U: Show the field "Authentication code"
        U->>W: Code from the app or a recovery code
        W->>A: POST /api/auth/login (with code)
        alt App code valid
            A-->>W: 200, set cookies
        else Recovery code valid
            A->>I: Redeem the code (usable only once)
            A-->>W: 200, set cookies
        else Code wrong
            A->>I: Count the failed attempt (lockout after several)
            A-->>W: 401 invalid_mfa_code
        end
    end
```

## Admin endpoints and log

```mermaid
flowchart TD
    Req["Request to /api/admin/..."] --> Auth{"Signed in?"}
    Auth -- no --> R401["401"]
    Auth -- yes --> Role{"Role Admin?"}
    Role -- no --> R403a["403"]
    Role -- yes --> Mfa{"Two-step active?<br/>(AdminMfaHandler)"}
    Mfa -- no --> R403b["403<br/>Hint: switch it on in the account overview"]
    Mfa -- yes --> Ok["Endpoint runs"]
    Ok --> Log["Log: report_resolved"]

    subgraph Events["Events in the security log"]
        E1["password_changed, password_reset"]
        E2["email_changed"]
        E3["mfa_enabled, mfa_disabled"]
        E4["account_deleted"]
        E5["report_resolved"]
    end
    Log -.-> Events
    Purge["Daily cleanup job:<br/>delete entries older than 365 days"] -.-> Events
```

Notes:

- Switching it off requires the password and a code. Afterwards the key is discarded.
- Recovery codes are shown once and become invalid after use.
- An admin without two-step verification can sign in, but sees only the hint to switch it on on admin pages.
- The page `/admin/audit` shows the latest 200 events, for admins only.
