# ATHENA

Plattform für kreative Portfolios (Arbeitsname). Vue/Nuxt-Frontend, ASP.NET Core API (.NET 10), PostgreSQL, S3-kompatibler Medienspeicher.

Stand: **Phase 6 abgeschlossen (bis auf Waisen-Aufräumen)** (Konto, Profile, Werke mit Sichtbarkeit und Freundes-Link, Discover mit Filtern, Zoom-Betrachter, Anzeige-Einstellungen, Audio-Werke mit Player; Upload-Assistent, Sammlungen und Serien, Highlights, Favoriten und Folgen; Kommentare mit Moderation, Anfrageformular, Teilen; Studio-Übersicht, Konto löschen, Datenexport, Aufräumjob; dazu MFA, Sicherheitsprotokoll, Speichergrenze, ZIP-Export; als Nächstes Phase 7). Bauphasen und Datenschutz-Plan: [docs/bauphasen.md](docs/bauphasen.md), Diagramme: [docs/diagrams/](docs/diagrams/).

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

4. Öffnen: <http://localhost:3000> (Discover). Den Systemstatus (API, Datenbank) zeigt <http://localhost:3000/status>.
5. Optional: Test-Konto für die Entwicklung anlegen (`powershell -File deploy/create-dev-user.ps1`), Zugangsdaten in [deploy/dev-test-account.md](deploy/dev-test-account.md).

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
| E2E (Playwright, axe) | Umgebung starten (API und `npm run dev`), dann `npm run test:e2e`. Ohne Browser-Download mit dem installierten Edge: `$env:E2E_BROWSER_CHANNEL="msedge"`. Die Tests legen Konten `e2e-*@example.com` an (danach in der Entwicklungsdatenbank löschen). |

Die Integrationstests brauchen eine PostgreSQL-Datenbank und legen pro Testklasse eine eigene Datenbank `athena_test_*` an (und löschen sie danach).
Verbindung über die Umgebungsvariable `TEST_DB_CONNECTION` (Benutzer mit `CREATEDB`-Recht, Standard: der lokale Entwicklungsbenutzer `athena`).
Ist keine Datenbank erreichbar, werden sie lokal übersprungen; in der CI (`CI=true`) oder mit `REQUIRE_TEST_DB=1` schlagen sie dann fehl.

## Datenbank-Migrationen

Das EF-Werkzeug ist als lokales Tool im Repo festgelegt (`dotnet tool restore`).

```powershell
cd api
dotnet tool restore
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet ef migrations add NameDerMigration --project src/Athena.Api --startup-project src/Athena.Api --output-dir Infrastructure/Persistence/Migrations
dotnet ef database update --project src/Athena.Api --startup-project src/Athena.Api
```

Ein Test schlägt fehl, wenn das Modell geändert wurde, ohne eine Migration zu erzeugen.

## Authentifizierung (Überblick)

- Access Token (JWT, 15 min) und Refresh Token (zufällig, nur als Hash gespeichert) liegen in HttpOnly-Cookies, nie im Browser-Speicher.
- Zustandsändernde Anfragen (`POST`, `PUT`, `PATCH`, `DELETE`) brauchen ein CSRF-Token im Header `X-XSRF-TOKEN`:
  zuerst `GET /api/auth/csrf`, nach Login und Logout erneut holen (das Token ist an den Anmeldezustand gebunden).
- Refresh-Tokens rotieren bei jeder Erneuerung. Ein wiederverwendetes Token (nach 10 s Gnadenfrist) widerruft die ganze Sitzung.
- Sitzungen sind einzeln widerrufbar (`GET/DELETE /api/auth/sessions`), ein Widerruf wirkt sofort.
- Rollen: `User` (jeder Nutzer) und `Admin`. Einen ersten Admin gibt es noch nicht automatisch; die Verwaltung folgt später.

## Medien in der Entwicklung

Hochgeladene Profilbilder liegen lokal in `api/src/Athena.Api/.media/` und werden über `/api/media/...` ausgeliefert. Bilder werden geprüft (Format am Inhalt, Größen- und Pixelgrenzen),
zugeschnitten, verkleinert und als WebP neu gespeichert; EXIF- und GPS-Daten gehen dabei verloren, das Original wird nicht aufbewahrt.
Für den Betrieb ersetzt ein S3-kompatibler Speicher (z. B. R2) den lokalen Ordner hinter derselben Schnittstelle (`IMediaStorage`).

## E-Mail in der Entwicklung

Solange kein Mailserver angebunden ist, schreibt die API jede Mail (zum Beispiel den Bestätigungslink) als Textdatei nach
`api/src/Athena.Api/.dev-mail/` und ins Log. Der echte Versand (SMTP oder Anbieter) kommt vor dem ersten Deployment.

## Konfiguration

Alles Betriebsspezifische kommt aus Umgebungsvariablen (siehe `deploy/.env.example`). Die API prüft die Konfiguration beim Start und
bricht mit einer klaren Meldung ab, wenn etwas fehlt oder in Produktion unsicher ist (zum Beispiel ein zu kurzer oder
ein Entwicklungs-Signierschlüssel).

## Konventionen

- Code, Tabellen, Endpunkte, Oberfläche, API-Meldungen und Systemmails sind Englisch (Oberflächentexte in `web/i18n/locales/en.json`). Weitere Sprachen sind vorbereitet, siehe `docs/bauphasen.md`, Abschnitt 7. Kommentare im Code und die Doku sind teils noch Deutsch.
- Farben ausschließlich über Tokens (`web/app/assets/styles/tokens.css`), Stylelint verbietet Hex-Werte in Komponenten.
- Öffentliche Seiten per SSR, `/studio/**` und `/konto/**` als SPA.
- Feature-Module in `api/src/Athena.Api/Features/*` dürfen sich nicht gegenseitig referenzieren (Architekturtest).
