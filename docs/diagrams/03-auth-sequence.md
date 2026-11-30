# Authentifizierung: Login, Refresh-Rotation, Logout

JWT als Access Token (kurz) und zufälliges Refresh Token (nur als Hash gespeichert), beide in HttpOnly-Cookies.
Ein bereits benutztes Refresh Token außerhalb der Gnadenfrist gilt als Diebstahlsindiz und widerruft die ganze Familie.

```mermaid
sequenceDiagram
    autonumber
    actor Nutzer
    participant B as Browser (Nuxt Client)
    participant API as ASP.NET Core API
    participant DB as PostgreSQL

    rect rgb(240, 240, 255)
    Note over Nutzer,DB: Login
    B->>API: GET /api/auth/csrf
    API-->>B: Anti-Forgery-Token
    Nutzer->>B: E-Mail und Passwort
    B->>API: POST /api/auth/login (X-XSRF-TOKEN, credentials include)
    API->>DB: Identity prüfen (Hash, Lockout, E-Mail bestätigt)
    API->>DB: RefreshToken speichern (neue FamilyId, TokenHash)
    API-->>B: 200 + Set-Cookie at (JWT, 10-15 min) + Set-Cookie rt (Path /api/auth)
    end

    Note over B,API: Normaler Aufruf
    B->>API: Anfrage mit Cookie at
    API->>API: Signatur, Issuer, Audience, Ablauf prüfen. CSRF-Header bei Schreibzugriffen prüfen
    API-->>B: 200

    Note over B,DB: Access Token abgelaufen
    B->>API: Anfrage mit abgelaufenem at
    API-->>B: 401
    B->>API: POST /api/auth/refresh (rt-Cookie, CSRF-Header). Parallele Requests warten auf diesen einen Aufruf
    API->>DB: Token per Hash suchen

    alt Token gültig und noch nicht benutzt
        API->>DB: altes Token als benutzt markieren, neues Token (gleiche FamilyId) speichern
        API-->>B: 200 + neue Cookies at und rt
    else bereits benutzt, innerhalb Gnadenfrist (ca. 10 s)
        API-->>B: 200 + aktuelles Token der Familie (mehrere Tabs)
    else bereits benutzt, nach Gnadenfrist (Diebstahlsverdacht)
        API->>DB: gesamte FamilyId widerrufen
        API-->>B: 401 + Cookies löschen
        B-->>Nutzer: Weiterleitung zum Login
    else abgelaufen oder widerrufen
        API-->>B: 401 + Cookies löschen
    end

    Note over B,DB: Logout und Sitzung widerrufen
    B->>API: POST /api/auth/logout (CSRF-Header)
    API->>DB: Familie widerrufen
    API-->>B: 204 + Cookies löschen
    Note right of API: Überall abmelden widerruft alle Sitzungen. Jede authentifizierte Anfrage prüft zusätzlich, ob die Sitzung (sid im Token) noch aktiv ist, ein Widerruf wirkt daher sofort. Passwort ändern beendet alle anderen Sitzungen, Passwort zurücksetzen alle.
```
