# Upload-Assistent

Neue Werke entstehen im Studio unter `/studio/works/new` in vier Schritten. Der Assistent legt sofort einen Entwurf „Untitled work“ an; der Schritt steht in der Adresse (`?work=<id>&step=<n>`), so überlebt er ein Neuladen. Jeder Schritt speichert für sich.

```mermaid
stateDiagram-v2
    [*] --> Files : Neues Werk
    Files : 1. Dateien
    Details : 2. Details
    Visibility : 3. Sichtbarkeit
    Review : 4. Prüfen
    Done : Fertig

    Files --> Details : Weiter (Entwurf und Dateien gespeichert)
    Details --> Files : Zurück
    Details --> Visibility : Weiter (Titel, Disziplin, Jahr gespeichert)
    Visibility --> Details : Zurück
    Visibility --> Review : Weiter (Sichtbarkeit und Datum gespeichert)
    Review --> Visibility : Zurück
    Review --> Done : Veröffentlichen oder Speichern
    Done --> [*]

    note right of Files
        Bild: bis zu 10 Dateien, WebP-Größen,
        EXIF entfernt, Alt-Text je Bild.
        Audio: eine Datei MP3 oder WAV,
        Tags entfernt, Cover optional.
        Die Art ist danach nicht mehr änderbar.
    end note
    note right of Review
        Checkliste: Titel, Alt-Text,
        Audiodatei bei Audio.
        Fehlendes sperrt nur Öffentlich.
    end note
```

Was im Hintergrund passiert:

```mermaid
sequenceDiagram
    autonumber
    actor K as Künstler
    participant W as Studio (SPA)
    participant A as API
    participant M as Media-Modul
    participant D as PostgreSQL

    K->>W: Neues Werk, Art wählen (Bild oder Audio)
    W->>A: POST /api/me/works (title Untitled work, visibility draft)
    A->>D: Entwurf speichern (Slug folgt dem Titel)
    A-->>W: 201 mit Werk-Id
    K->>W: Dateien auswählen
    W->>A: Datei hochladen
    A->>M: Prüfen, umwandeln, Metadaten entfernen
    M-->>A: MediaAsset mit Varianten
    A->>D: Werk-Bild oder Audiodatei verknüpfen
    K->>W: Details und Sichtbarkeit eintragen
    W->>A: PUT /api/me/works/id
    A->>D: Titel ändert den Slug nur, solange has_been_public falsch ist
    K->>W: Veröffentlichen
    W->>A: PUT /api/me/works/id (visibility public)
    A->>A: Audio ohne Datei wird abgelehnt
    A->>D: has_been_public setzen, Slug einfrieren
    A-->>W: 200, Link zur öffentlichen Seite
```
