# Zwei-Faktor-Anmeldung und Sicherheitsprotokoll

Stand Phase 6. Die Zwei-Faktor-Anmeldung (TOTP, Authenticator-App) ist für alle Nutzer freiwillig und für Admin-Endpunkte Pflicht. Das Sicherheitsprotokoll speichert nur Ereignisname, Zeit, Konto-Id und eine kurze Angabe, keine IP und keine E-Mail-Adresse.

## Einrichten

```mermaid
sequenceDiagram
    autonumber
    actor U as Nutzer
    participant W as Browser (Konto-Seite)
    participant A as API (MfaEndpoints)
    participant I as ASP.NET Identity
    participant L as Sicherheitsprotokoll

    U->>W: "Set up two-step verification"
    W->>A: POST /api/me/mfa/setup
    A->>I: Authenticator-Schlüssel neu erzeugen
    A-->>W: Schlüssel (in Vierergruppen) und otpauth-Adresse
    U->>U: Schlüssel in der Authenticator-App eintragen
    U->>W: 6-stelligen Code eingeben
    W->>A: POST /api/me/mfa/enable (code)
    A->>I: Code prüfen (30 s, SHA-1)
    alt Code stimmt
        A->>I: Zwei-Faktor einschalten, 10 Wiederherstellungscodes erzeugen
        A->>L: mfa_enabled
        A-->>W: 200 mit Wiederherstellungscodes (einmalig sichtbar)
    else Code falsch
        A-->>W: 400 invalid_mfa_code
    end
```

## Anmeldung mit Zwei-Faktor

```mermaid
sequenceDiagram
    autonumber
    actor U as Nutzer
    participant W as Browser (Anmeldeseite)
    participant A as API (Login)
    participant I as ASP.NET Identity

    U->>W: E-Mail und Passwort
    W->>A: POST /api/auth/login
    A->>I: Konto gesperrt? Passwort prüfen
    alt Passwort falsch oder Konto gesperrt
        A-->>W: 401 (gleiche Antwort für beides)
    else Passwort richtig und Zwei-Faktor aus
        A-->>W: 200, Cookies setzen
    else Passwort richtig und Zwei-Faktor an, kein Code
        A-->>W: 401 mfa_required
        W->>U: Feld "Authentication code" einblenden
        U->>W: Code aus der App oder Wiederherstellungscode
        W->>A: POST /api/auth/login (mit code)
        alt App-Code gültig
            A-->>W: 200, Cookies setzen
        else Wiederherstellungscode gültig
            A->>I: Code verbrauchen (nur einmal nutzbar)
            A-->>W: 200, Cookies setzen
        else Code falsch
            A->>I: Fehlversuch zählen (Sperre nach mehreren)
            A-->>W: 401 invalid_mfa_code
        end
    end
```

## Admin-Endpunkte und Protokoll

```mermaid
flowchart TD
    Req["Anfrage an /api/admin/..."] --> Auth{"Angemeldet?"}
    Auth -- nein --> R401["401"]
    Auth -- ja --> Role{"Rolle Admin?"}
    Role -- nein --> R403a["403"]
    Role -- ja --> Mfa{"Zwei-Faktor aktiv?<br/>(AdminMfaHandler)"}
    Mfa -- nein --> R403b["403<br/>Hinweis: in der Kontoübersicht einschalten"]
    Mfa -- ja --> Ok["Endpunkt wird ausgeführt"]
    Ok --> Log["Protokoll: report_resolved"]

    subgraph Ereignisse["Ereignisse im Sicherheitsprotokoll"]
        E1["password_changed, password_reset"]
        E2["email_changed"]
        E3["mfa_enabled, mfa_disabled"]
        E4["account_deleted"]
        E5["report_resolved"]
    end
    Log -.-> Ereignisse
    Purge["Aufräumjob täglich:<br/>Einträge älter als 365 Tage löschen"] -.-> Ereignisse
```

Hinweise:

- Das Ausschalten verlangt Passwort und einen Code. Danach wird der Schlüssel verworfen.
- Wiederherstellungscodes werden einmalig angezeigt und nach Gebrauch ungültig.
- Ein Admin ohne Zwei-Faktor kann sich anmelden, sieht aber auf Admin-Seiten nur den Hinweis zum Einschalten.
- Die Seite `/admin/audit` zeigt die letzten 200 Ereignisse, nur für Admins.
