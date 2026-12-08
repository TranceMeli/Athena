# Aufbau und Betrieb

Aktuell läuft alles lokal ohne Docker (Entwicklung). Gestrichelt ist die geplante Umgebung für den späteren Betrieb; Hoster, Domain und Mail-Anbieter sind noch offen.

```mermaid
flowchart TB
    Browser["Browser"]

    subgraph Local["Lokal (heute)"]
        Nuxt["Nuxt 4 Dev-Server :3000<br/>öffentlich SSR, /studio und /account SPA"]
        Api["ASP.NET Core API :8081<br/>Module: Identity, Profiles, Disciplines,<br/>Media, Works, Social, Conversations"]
        Db[("PostgreSQL<br/>Datenbank athena")]
        Media[/"Medien auf Platte<br/>api/src/Athena.Api/.media"/]
        Mail[/"Mails als Dateien<br/>(Entwicklungs-Postfach)"/]
    end

    subgraph Planned["Geplant für den Betrieb"]
        Caddy["Reverse Proxy (z. B. Caddy)<br/>eine Herkunft, TLS"]
        Smtp["SMTP-Anbieter"]
        Store[/"Objektspeicher (z. B. R2)<br/>hinter derselben Speicher-Schnittstelle"/]
    end

    Browser -->|"Seiten"| Nuxt
    Browser -->|"/api (Cookies)"| Api
    Nuxt -->|"SSR holt öffentliche Daten"| Api
    Api --> Db
    Api -->|"IMediaStorage: LocalDisk"| Media
    Api --> Mail

    Browser -.-> Caddy
    Caddy -.-> Nuxt
    Caddy -.-> Api
    Api -.-> Smtp
    Api -.-> Store

    classDef planned stroke-dasharray: 5 3
    class Caddy,Smtp,Store planned
```

Hinweise:

- Medien werden nicht über statische Pfade ausgeliefert, sondern über die API (`/api/media/...`). So gelten dieselben Sichtbarkeitsregeln, und Audio unterstützt Range-Anfragen.
- Bilder werden beim Hochladen mit SkiaSharp in WebP-Größen (s, m, l) umgewandelt, EXIF-Daten fallen weg. Audiodateien (MP3, WAV bis 100 MB) werden von Tags befreit.
- Es gibt kein Docker, kein MinIO und kein Mailpit. Der Wechsel auf einen Objektspeicher und SMTP ändert nur die Konfiguration.
- Die Datenbankstruktur kommt aus EF-Core-Migrationen (`dotnet ef`), nie aus manuellen Skripten.
