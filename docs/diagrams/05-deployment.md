# Architektur und Deployment (ein Origin)

Ein Reverse Proxy führt Nuxt und API unter einem Origin zusammen, daher genügt `SameSite=Lax` oder `Strict` und CORS entfällt.
Lokal ersetzt MinIO den Objektspeicher und Mailpit den E-Mail-Dienst. Der Hoster ist noch offen.

```mermaid
flowchart TB
    Besucher(["Besucher"])
    Kuenstler(["Künstler"])

    subgraph Host["Docker Compose / Host"]
        Proxy["Reverse Proxy<br/>Caddy, TLS"]

        subgraph Nuxt["Nuxt (Node)"]
            SSR["Öffentliche Seiten<br/>SSR: Profil, Werk, Sammlung, Entdecken"]
            SPA["Studio und Konto<br/>SPA, ssr false"]
        end

        subgraph Api["ASP.NET Core API (.NET 10), modularer Monolith"]
            Identity["Identity<br/>Auth, JWT, Refresh"]
            Profiles["Profiles"]
            Works["Works"]
            Collections["Collections"]
            Comments["Comments"]
            Media["Media<br/>Presigned URLs"]
            Discovery["Discovery"]
        end

        DB[("PostgreSQL")]
    end

    Storage[("Objektspeicher<br/>R2 oder S3, lokal MinIO")]
    Mail["E-Mail-Dienst<br/>lokal Mailpit"]

    Besucher --> Proxy
    Kuenstler --> Proxy
    Proxy -- "alles außer /api" --> SSR
    Proxy -- "/studio, /konto" --> SPA
    Proxy -- "/api" --> Api

    SSR -- "serverseitige Abfragen, leitet Cookies weiter" --> Api
    SPA -- "Fetch mit Cookies" --> Api

    Identity --> DB
    Profiles --> DB
    Works --> DB
    Collections --> DB
    Comments --> DB
    Discovery --> DB

    Media -- "Presigned Upload und Download" --> Storage
    Besucher -. "Medien über Custom Domain" .-> Storage
    Identity --> Mail
```
