# Setup and operation

Currently everything runs locally without Docker (development). Dashed is the planned environment for later operation; host, domain and mail provider are still open.

```mermaid
flowchart TB
    Browser["Browser"]

    subgraph Local["Local (today)"]
        Nuxt["Nuxt 4 dev server :3100<br/>public pages SSR, /studio and /account SPA"]
        Api["ASP.NET Core API :8081<br/>Modules: Identity, Profiles, Disciplines,<br/>Media, Works, Social, Conversations"]
        Db[("PostgreSQL<br/>database athena")]
        Media[/"Media on disk<br/>api/src/Athena.Api/.media"/]
        Mail[/"Mails as files<br/>(development mailbox)"/]
    end

    subgraph Planned["Planned for operation"]
        Caddy["Reverse proxy (e.g. Caddy)<br/>one origin, TLS"]
        Smtp["SMTP provider"]
        Store[/"Object storage (e.g. R2)<br/>behind the same storage interface"/]
    end

    Browser -->|"pages"| Nuxt
    Browser -->|"/api (cookies)"| Api
    Nuxt -->|"SSR fetches public data"| Api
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

Notes:

- Media is not served from static paths but through the API (`/api/media/...`). That way the same visibility rules apply, and audio supports range requests.
- Images are converted into WebP sizes (s, m, l) with SkiaSharp on upload, EXIF data is dropped. Audio files (MP3, WAV up to 100 MB) are stripped of tags.
- There is no Docker, no MinIO and no Mailpit in this setup. Switching to object storage and SMTP only changes the configuration.
- The database structure comes from EF Core migrations (`dotnet ef`), never from manual scripts.
- `branding/start-athena.ps1` starts API and Nuxt locally and opens the browser (the desktop shortcut "ATHENA" runs it).
