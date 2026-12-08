# Anmeldung, Sitzung und Token-Erneuerung

Stand Phase 1. Zwei HttpOnly-Cookies: `athena_at` (JWT, 15 Minuten) und `athena_rt` (undurchsichtiges Refresh-Token, nur als Hash in der Datenbank). Jede Sitzung ist eine Token-Familie (`family_id`) und läuft höchstens 90 Tage ab `session_started_at`.

```mermaid
sequenceDiagram
    autonumber
    actor U as Nutzer
    participant W as Browser (Nuxt)
    participant A as API
    participant D as PostgreSQL

    U->>W: E-Mail und Passwort eingeben
    W->>A: POST /api/auth/login (Origin und X-XSRF-TOKEN)
    A->>A: Ratenbegrenzung, Origin-Liste, Passwort prüfen
    A->>D: Neue Familie, Refresh-Token als Hash speichern
    A-->>W: Set-Cookie athena_at (15 min) und athena_rt (HttpOnly, SameSite)
    Note over W,A: Der Browser sendet die Cookies bei jeder Anfrage mit.

    W->>A: GET /api/me (athena_at)
    A->>D: Ist die Sitzung noch aktiv? (nicht widerrufen)
    A-->>W: 200 mit Nutzerdaten

    Note over W,A: Das JWT ist abgelaufen.
    W->>A: GET /api/me/works
    A-->>W: 401
    W->>A: POST /api/auth/refresh (athena_rt)
    A->>D: Token per Hash suchen
    alt Token gültig und noch nicht benutzt
        A->>D: Als benutzt markieren, Nachfolger in derselben Familie anlegen
        A-->>W: Neue Cookies athena_at und athena_rt
        W->>A: Ursprüngliche Anfrage wiederholen
        A-->>W: 200
    else Token wurde kürzlich benutzt (Gnadenfrist 10 s)
        A-->>W: Neue Cookies ohne Widerruf, z. B. bei zwei Tabs gleichzeitig
    else Token wurde später erneut vorgelegt (Wiederverwendung)
        A->>D: Ganze Familie widerrufen
        A-->>W: 401, Cookies löschen, neu anmelden
    else Sitzung älter als 90 Tage oder widerrufen
        A-->>W: 401, neu anmelden
    end

    U->>W: Abmelden oder Sitzung in der Kontoübersicht beenden
    W->>A: POST /api/auth/logout
    A->>D: Familie widerrufen
    A-->>W: Cookies löschen
```

Schutzmaßnahmen im Überblick:

- Schreibende Anfragen brauchen den Header `X-XSRF-TOKEN` und einen erlaubten `Origin`.
- Die Sitzung wird bei jeder Anfrage gegen die Datenbank geprüft. Ein beendete Sitzung wirkt deshalb sofort, nicht erst nach Ablauf des JWT.
- Passwort ändern, E-Mail ändern und Rollenwechsel erneuern den Security Stamp und beenden die übrigen Sitzungen.
- Anmeldung, Registrierung, Passwort-Reset und Refresh sind ratenbegrenzt.
