# ATHENA

Plattform für kreative Portfolios (Arbeitsname). Vue/Nuxt-Frontend, ASP.NET Core API (.NET 10), PostgreSQL, S3-kompatibler Medienspeicher.

Stand: **Phase 0 (Fundament)**. Konzept, Datenmodell und Diagramme: [docs/](docs/).

## Struktur

```
api/      .NET 10 Solution (src/Athena.Api, tests/*)
web/      Nuxt 4 (Vue 3, TypeScript, SCSS, eigene Design-Tokens, kein Tailwind)
deploy/   Docker Compose, Caddy-Proxy, .env.example
docs/     Diagramme (Mermaid, siehe docs/diagrams), Entscheidungen
```

## Voraussetzungen

- .NET 10 SDK
- Node.js 24 und npm
- PostgreSQL 17 oder neuer (lokal installiert **oder** per Docker)
- Optional: Docker (für `deploy/compose.yaml`, Testcontainers-Tests und MinIO/Mailpit)

## Schnellstart (ohne Docker, nur Datenbank nötig)

1. Datenbank und Benutzer anlegen (einmalig), passend zu `api/src/Athena.Api/appsettings.Development.json`:
   Benutzer `athena`, Passwort `change-me-local-only`, Datenbank `athena`.
2. API starten (Port 8081):

   ```powershell
   cd api/src/Athena.Api
   dotnet run --launch-profile http
   ```

3. Frontend starten (Port 3000, leitet `/api` in der Entwicklung an die API weiter):

   ```powershell
   cd web
   npm install
   npm run dev
   ```

4. Öffnen: <http://localhost:3000>. Die Startseite zeigt den Systemstatus (API, Datenbank).

## Mit Docker (Infrastruktur und Ein-Origin-Proxy)

```powershell
cd deploy
Copy-Item .env.example .env
docker compose --env-file .env up -d db minio mailpit proxy
```

Dann API und Nuxt wie oben nativ starten und <http://localhost:8080> öffnen (der Proxy führt `/api` und Nuxt unter einem Origin zusammen).
Mailpit: <http://localhost:8025>, MinIO-Konsole: <http://localhost:9001>.

## Tests und Prüfungen

| Was | Befehl |
|---|---|
| API-Tests (Unit, Architektur, Integration) | `dotnet test api/Athena.sln` |
| Frontend-Unit-Tests (inkl. Kontrast der Tokens) | `cd web; npm test` |
| ESLint / Stylelint / Typen | `npm run lint`, `npm run lint:css`, `npm run typecheck` |
| E2E (Playwright, axe) | `npx playwright install chromium`, dann `npm run test:e2e` (Umgebung muss laufen) |

Die Integrationstests mit echter Datenbank (Testcontainers) werden ohne Docker übersprungen und laufen in der CI.

## Konfiguration

Alles Betriebsspezifische kommt aus Umgebungsvariablen (siehe `deploy/.env.example`). Die API prüft die Konfiguration beim Start und
bricht mit einer klaren Meldung ab, wenn etwas fehlt oder in Produktion unsicher ist (zum Beispiel ein zu kurzer oder
ein Entwicklungs-Signierschlüssel).

## Konventionen

- Code, Tabellen und Endpunkte auf Englisch, Oberfläche auf Deutsch (Texte in `web/i18n/locales/de.json`).
- Farben ausschließlich über Tokens (`web/app/assets/styles/tokens.css`), Stylelint verbietet Hex-Werte in Komponenten.
- Öffentliche Seiten per SSR, `/studio/**` und `/konto/**` als SPA.
- Feature-Module in `api/src/Athena.Api/Features/*` dürfen sich nicht gegenseitig referenzieren (Architekturtest).
