# Ein Werk ansehen

Vier Wege führen zu einem Werk: die öffentliche Adresse, der Freundes-Link des Werks, der Freundes-Link einer Sammlung und der Besitzer selbst im Studio-Vorschaumodus. Die öffentliche Seite wird serverseitig gerendert (SSR) und liefert Open-Graph-Daten.

```mermaid
sequenceDiagram
    autonumber
    actor B as Besucher
    participant N as Nuxt (SSR)
    participant A as API
    participant D as PostgreSQL

    B->>N: GET /@name/slug
    N->>A: GET /api/profiles/name/works/slug
    A->>D: Werk laden (nicht gelöscht, Profil passt)
    A->>A: Sichtbarkeit prüfen, publish_at gegen die Uhr
    alt Öffentlich oder Datum erreicht
        A->>D: Bilder, Audio, Serie und Nachbarn laden
        A-->>N: 200 mit Werk, Serie (Position, Vorher, Nachher)
        N-->>B: HTML mit Open-Graph-Tags
        B->>A: Bilder und Audio über /api/media (Range bei Audio)
    else Privat, Entwurf ohne Datum oder gelöscht
        A-->>N: 404 (Besitzer sieht sein Werk über den Studio-Weg)
        N-->>B: 404-Seite, nichts verrät, dass es das Werk gibt
    end

    B->>N: GET /s/TOKEN (Freundes-Link eines Werks)
    N->>A: GET /api/shared/TOKEN
    A->>D: SHA-256 des Tokens suchen, Ablauf und Widerruf prüfen
    alt Link gültig
        A-->>N: 200 mit dem Werk
        N-->>B: HTML mit noindex und ohne Referrer
    else Unbekannt, widerrufen oder abgelaufen
        A-->>N: 404
        N-->>B: 404-Seite
    end

    B->>N: GET /sc/TOKEN/slug (Freundes-Link einer Sammlung)
    N->>A: GET /api/shared/collections/TOKEN/works/slug
    A->>D: Link prüfen, Werk muss in der Sammlung liegen
    A-->>N: 200 auch für ein privates Werk (Entwürfe nie)
    N-->>B: HTML mit noindex
```

Merkmale:

- Das Slug-Segment `c` ist reserviert: `/@name/c/slug` ist eine Sammlung oder Serie, alles andere ein Werk.
- Fehlende und nicht erlaubte Werke geben dieselbe Antwort (404), damit die Sichtbarkeit nicht erraten werden kann.
- Nur der Hash des Freundes-Links liegt in der Datenbank. Den Klartext sieht der Besitzer genau einmal beim Erzeugen.
- Unter dem Werk laden Kommentare (`/api/profiles/{username}/works/{slug}/comments`) und das Anfrage-Formular nur im Browser nach. Über einen Freundes-Link erscheinen beide nicht.
