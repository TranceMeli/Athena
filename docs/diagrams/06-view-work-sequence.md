# Werk aufrufen: Sichtbarkeit, Freundes-Link, SSR

Die API verrät bei nicht erlaubtem Zugriff nicht, ob ein Werk existiert (immer 404).

```mermaid
sequenceDiagram
    autonumber
    actor Besucher
    participant N as Nuxt (SSR)
    participant API as Works-API
    participant DB as PostgreSQL

    Besucher->>N: GET /@miravalen/works/nebel-ueber-dem-hafen (optional ?share=TOKEN)
    N->>API: GET /api/works/profil/slug (Cookies des Besuchers weitergeleitet)
    API->>DB: Werk laden (ohne Soft Delete)

    alt Besucher ist Besitzer oder Admin
        API-->>N: 200 Vollansicht mit Studio-Aktionen
    else Public und publish_at leer oder erreicht
        API-->>N: 200 öffentlich
    else Private und gültiger ShareLink-Token
        API->>DB: Hash des Tokens suchen (nicht widerrufen, nicht abgelaufen, Ziel passt)
        API-->>N: 200 nur ansehen, Kommentieren nicht möglich
    else Entwurf, geplant, Private ohne Link oder ungültiger Link
        API-->>N: 404 ohne Hinweis auf die Existenz
    end

    N-->>Besucher: fertiges HTML mit Titel und Open-Graph-Tags. Bei Link-Zugriff: noindex und Referrer-Policy no-referrer
    Besucher->>Besucher: Bilder und Audio von der Medien-Domain laden
```
