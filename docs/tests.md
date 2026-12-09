# Tests

Stand: Phase 6 inklusive MFA, Sicherheitsprotokoll, Speichergrenze und ZIP-Export.

## Überblick

| Ebene | Werkzeug | Anzahl | Wo | Was sie prüft |
|---|---|---|---|---|
| Architektur | xUnit + NetArchTest | 2 | `api/tests/Athena.ArchitectureTests` | Modulgrenzen: Features nutzen nur `Common/Contracts` anderer Module, nie deren Entitäten oder DbSets |
| Unit (API) | xUnit | 161 | `api/tests/Athena.UnitTests` | Validierung, Bild- und Audioverarbeitung, Konfiguration, Benutzernamen-Regeln, Speicher |
| Integration (API) | xUnit + `WebApplicationFactory` + PostgreSQL | 172 | `api/tests/Athena.IntegrationTests` | Alle HTTP-Endpunkte gegen eine echte Datenbank |
| Unit (Web) | Vitest | 133 | `web/tests` | Hilfsfunktionen, API-Client, Zustände, Theme und Tokens |
| E2E | Playwright (Chromium, lokal Edge) | 82 | `web/e2e` | Ganze Abläufe im Browser, dazu Barrierefreiheit mit axe |
| Statisch | ESLint, Stylelint, `nuxt typecheck` | – | `web` | Code-Stil, Design-Tokens (keine Farbwerte außerhalb der Tokens), Typen |

Zuletzt grün: .NET 2 + 161 + 172, Vitest 133, E2E 82 von 82 (rund 7 Minuten, ein Worker).

## Ausführen

Voraussetzung: PostgreSQL läuft lokal, die Zugangsdaten stehen in `api/src/Athena.Api/appsettings.Development.json`.

```powershell
cd C:\Athena\api
dotnet test
```

```powershell
cd C:\Athena\web
npm test
npm run lint
npm run lint:css
npm run typecheck
```

Für die E2E-Tests müssen API (Port 8081) und Nuxt-Dev-Server (Port 3000) laufen:

```powershell
cd C:\Athena\api\src\Athena.Api
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --no-launch-profile --urls http://localhost:8081
```

```powershell
cd C:\Athena\web
npm run dev
```

```powershell
cd C:\Athena\web
$env:E2E_BROWSER_CHANNEL = "msedge"
npm run test:e2e
```

`E2E_BROWSER_CHANNEL=msedge` (oder `chrome`) nutzt den installierten Browser, dann ist kein Browser-Download nötig. Die E2E-Tests laufen nacheinander (ein Worker), weil sie Konten anlegen und Mails aus einem gemeinsamen Ordner lesen.

Nach einem E2E-Lauf bleiben Testkonten in der Entwicklungsdatenbank (`e2e-…@example.com`). Aufräumen:

```sql
delete from users where email like 'e2e-%@example.com';
```

Danach die verwaisten Ordner unter `api/src/Athena.Api/.media/profiles` löschen.

## Architekturtests

`FeatureBoundaryTests` stellt sicher, dass das Modulkonzept hält: Ein Feature (Identity, Profiles, Works, Media, Social, Conversations) darf von anderen Features nur die Verträge in `Common/Contracts` verwenden. Greift ein Modul auf Entitäten oder DbSets eines anderen zu, schlägt der Test fehl. So bleibt der modulare Monolith später teilbar.

## Unit-Tests (API)

| Datei | Thema |
|---|---|
| `AuthValidationTests` | E-Mail, Passwortlänge, Registrierungsfelder |
| `UsernamePolicyTests` | erlaubte Zeichen, reservierte Namen |
| `ProfileValidationTests`, `WorkValidationTests` | Längen, Pflichtfelder, erlaubte Werte |
| `ImageProcessorTests` | Formate, Maße, EXIF und GPS werden entfernt, Dekompressionsbomben abgelehnt |
| `AudioProcessorTests` | WAV und MP3, Tags (Metadaten) werden entfernt, kaputte Dateien abgelehnt |
| `LocalDiskMediaStorageTests` | Schreiben, Lesen, Löschen, kein Pfad außerhalb des Medienordners |
| `OwnerAuthorizationHandlerTests` | Nur der Besitzer darf ändern |
| `AthenaOptionsValidatorTests` | Konfiguration mit unzulässigen Werten stoppt den Start |
| `FlatEnvironmentMappingTests` | Umgebungsvariablen werden korrekt in die Konfiguration übertragen |

## Integrationstests (API)

Jede Testklasse bekommt eine eigene Datenbank (`TestDatabase`), die Mails werden abgefangen (`CapturingEmailSender`). Getestet wird über echte HTTP-Aufrufe mit Cookies und CSRF-Header (`TestClient`).

| Datei | Themen |
|---|---|
| `RegistrationTests`, `AuthFlowTests` | Registrierung ohne Hinweis auf bekannte Adressen, E-Mail-Bestätigung, Login, Refresh-Rotation, Wiederverwendung von Refresh-Token, Passwort ändern und zurücksetzen, E-Mail ändern, Sitzungen, Admin-Rolle (nur mit MFA) |
| `RateLimitTests` | 429 mit Problemcode bei zu vielen Auth-Anfragen |
| `MfaAndAuditApiTests` | MFA einrichten, Login mit Code, Wiederherstellungscode (einmalig), Ausschalten mit Passwort und Code, Sicherheitsprotokoll nur für Admins und ohne E-Mail-Adresse, ZIP-Export der Dateien |
| `StorageLimitApiTests` | Upload wird abgelehnt (`storage_limit_reached`), wenn der Speicher des Profils voll ist |
| `ProfileApiTests` | Profil lesen und ändern, Avatar und Banner, Besitzerprüfung |
| `WorksApiTests`, `MediaApiTests`, `AudioApiTests` | Werke mit Sichtbarkeit (privat, Entwurf, geplant, öffentlich, Freundes-Link), Bild- und Audio-Upload, Auslieferung nur für Berechtigte |
| `CollectionsApiTests` | Sammlungen, Serien, Reihenfolge, Highlights |
| `SocialApiTests` | Favoriten und Folgen, ohne öffentliche Zähler |
| `DiscoverApiTests` | Filter, Sortierung, nur öffentliche Inhalte |
| `ConversationsApiTests` | Kommentare, Antworten, Moderation, Meldungen (Admin), Anfrageformular mit Honeypot |
| `PrivacyApiTests` | Datenexport (JSON), Konto löschen mit Passwort, Löschung entfernt Dateien und anonymisiert Kommentare, Aufräumjob |
| `HealthEndpointsTests`, `DatabaseTests` | Statusseiten und Datenbankverbindung |

Hilfsklassen: `ApiFixture` (Testserver mit Konfiguration), `Totp` (berechnet Einmalcodes wie eine Authenticator-App), `TestImages`, `TestAudio` (Testdateien werden zur Laufzeit erzeugt, keine Binärdateien im Repo).

## Unit-Tests (Web)

Vitest prüft die Logik ohne Browser: API-Client (CSRF, Refresh bei 401, Fehlerobjekte), Wizard-Zustand des Upload-Assistenten, Betrachter (Zoom), Audio-Player, Profil- und Werk-Hilfen, Sammlungen, Anzeige-Einstellungen, Theme, Geräteerkennung und die Design-Tokens (`tokens.test.ts` liest `tokens.css` und prüft die Kontrastverhältnisse der Farbpaare).

## E2E-Tests (Playwright)

Jeder Test legt sein eigenes Konto an, bestätigt es über die Mail-Datei und meldet sich an. Schnelle Vorbereitung läuft über die API (`apiPost`, `apiUploadImage`), die geprüfte Funktion wird über die Oberfläche bedient.

| Datei | Themen |
|---|---|
| `home`, `discover` | Startseite ist die Entdecken-Seite, Statusseite, Farbmodus; Filter nach Medium, Jahr und Suche, Sortierung, leere Zustände, Filter über die Adresse |
| `auth` | Registrieren, Bestätigen, Anmelden, Passwort vergessen |
| `profile` | Profil bearbeiten, Avatar, Banner, öffentliche Seite |
| `works`, `wizard`, `audio` | Werke anlegen, ändern, löschen; Upload-Assistent in vier Schritten; Audio-Player |
| `collections` | Sammlungen, Serien, Highlights |
| `social` | Favoriten und Folgen |
| `conversations` | Kommentare, Meldungen, Anfrageformular, Teilen |
| `privacy` | Studio-Übersicht, Datenexport, Konto löschen, **MFA einrichten und beim Login abfragen** |
| `preferences` | Anzeige-Einstellungen (hell, dunkel, Schrift, Bewegung) |

**Barrierefreiheit:** Die wichtigsten Seiten werden zusätzlich mit axe im hellen und im dunklen Design geprüft. Der Test schlägt bei jedem Verstoß fehl.

## Screenshots

Die Bilder unten stammen aus dem laufenden System. Sie werden von einem eigenen Skript erzeugt, das nicht zur E2E-Suite gehört:

```powershell
cd C:\Athena\web
$env:E2E_BROWSER_CHANNEL = "msedge"
npm run docs:screenshots
```

Das Skript (`web/e2e-docs/screenshots.spec.ts`) legt ein Testkonto mit vier Werken an und speichert die Bilder in `docs/screenshots/`. Danach die Testkonten wie oben aufräumen.

### Startseite und Anmeldung

![Startseite](screenshots/home.png)

![Anmeldung und Registrierung](screenshots/login.png)

Getestet in `home.spec.ts` und `auth.spec.ts`. Das Login-Formular zeigt das Feld „Authentication code“ erst, wenn das Konto Zwei-Faktor-Anmeldung hat (`privacy.spec.ts`).

### Entdecken und Profil

![Entdecken](screenshots/discover.png)

![Öffentliches Profil mit Werken](screenshots/profile.png)

Getestet in `discover.spec.ts` und `profile.spec.ts`.

### Studio

![Studio-Übersicht](screenshots/studio-overview.png)

![Meine Werke](screenshots/studio-works.png)

![Upload-Assistent](screenshots/upload-wizard.png)

![Posteingang](screenshots/studio-inbox.png)

Getestet in `privacy.spec.ts` (Übersicht, ohne Tracking-Hinweis), `works.spec.ts`, `wizard.spec.ts` und `conversations.spec.ts`.

### Konto

![Konto mit Zwei-Faktor-Anmeldung, Datenexport und Konto löschen](screenshots/account.png)

Getestet in `auth.spec.ts` und `privacy.spec.ts`: Passwort und E-Mail ändern, Sitzungen, MFA, Download der Daten und der Dateien, Konto löschen mit Passwort und Bestätigung.

### Anzeige-Einstellungen

![Anzeige-Einstellungen](screenshots/preferences.png)

Getestet in `preferences.spec.ts`.

## Was bewusst nicht automatisch getestet wird

- Die Admin-Seiten (Meldungen, Sicherheitsprotokoll) im Browser: Sie sind über die Integrationstests abgedeckt, im E2E gibt es keinen Admin-Account.
- Echter Mailversand: Mails werden in der Entwicklung und in den E2E-Tests als Textdatei in einen Ordner geschrieben, in den Integrationstests im Speicher abgefangen.
- Lasttests und Penetrationstests: gehören zu Phase 8 (Deployment-Bereitschaft).
- Aufräumen von Waisen-Medien nach Upload-Fehlern: noch nicht gebaut.
