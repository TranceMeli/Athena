# Konto löschen und Aufräumen

Das Konto löscht der Nutzer selbst unter `/account`. Dateien gehen zuerst, dann das Konto; alles andere verschwindet über Fremdschlüssel (Kaskade). Kommentare auf fremden Seiten bleiben ohne Namen stehen (`author_user_id` wird leer).

```mermaid
sequenceDiagram
    autonumber
    actor U as Nutzer
    participant W as Konto-Seite
    participant A as API (Identity)
    participant M as Media-Modul
    participant D as PostgreSQL

    U->>W: Passwort eingeben, Bestätigung ankreuzen
    W->>A: DELETE /api/me/account (Passwort)
    A->>A: Passwort prüfen (falsch: 400, nichts passiert)
    A->>M: Alle Medien des Profils löschen (IMediaCleanup)
    M->>D: Einträge entfernen
    M->>M: Dateien von der Platte löschen
    A->>D: Konto löschen
    Note over D: Kaskade: Profil, Werke, Sammlungen, Links,<br/>Favoriten, Folgen, Sitzungen, eigene Anfragen.<br/>Kommentare auf fremden Seiten: Autor wird leer.
    A-->>W: 204, Cookies löschen
    A-)U: Mail: Konto gelöscht
    W-->>U: Seite "Your account was deleted"
```

Das nächtliche Aufräumen (`DeletedWorksPurger`, täglich und kurz nach dem Start) entfernt zusätzlich:

```mermaid
flowchart LR
    Job["Aufräumjob (täglich)"]
    W1["Werke und Sammlungen mit deleted_at älter als 30 Tage"]
    W2["Leere Entwürfe 'Untitled work' ohne Inhalt, älter als 30 Tage"]
    F["Mediendateien dieser Werke"]

    Job --> W1
    Job --> W2
    W1 --> F
```

Die Fristen stehen in `Athena:Retention` (`DeletedDays`, `AbandonedDraftDays`).
