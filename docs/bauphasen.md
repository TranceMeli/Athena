# Bauphasen und Datenschutz-Plan

Stand: 2026-11-30. Dieses Dokument ist der gemeinsame Plan für ATHENA: Phasen mit Status und der Datenschutz als Querschnittsthema, abgeleitet aus der Checkliste „DSGVO-konforme Webanwendungen". Es ist eine Arbeitsgrundlage und keine Rechtsberatung. Rechtstexte (Datenschutzerklärung, Impressum, Nutzungsbedingungen) sollten vor dem Start rechtlich geprüft werden.

Die Entscheidungen zur Architektur stehen in der Konzeptbeschreibung, die Diagramme in [diagrams/](diagrams/).

## 1. Phasenübersicht

Datenschutzaufgaben sind **fett** markiert und in Abschnitt 2 erklärt.

| Phase | Inhalt | Status |
|---|---|---|
| 0 Fundament | Repo, API-Gerüst, Nuxt, Tokens, CI, lokale Umgebung | erledigt |
| 1 Identity | Registrierung, E-Mail-Bestätigung, Login (JWT-Cookies), CSRF, Refresh-Rotation, Sitzungen, Passwort und E-Mail ändern, Rollen, Frontend | erledigt |
| 1.8 Nur Englisch | Oberfläche, API-Meldungen und Systemmails auf Englisch, englische Adressen (`/login`, `/account`, `/forgot-password` …), stabile Fehlercodes statt Texten, kein Sprach-Cookie. Weitere Sprachen später (Abschnitt 7) | erledigt |
| 2 Profil | Profil bearbeiten (Banner, Bild, Bio, Links), Disziplinen, öffentliche Profilseite per SSR. **Footer mit Pflichtlinks und Imprint-Platzhalter (`/imprint`), Verarbeitungsverzeichnis beginnen, Passwort-Hash-Iterationen prüfen** | erledigt |
| 3 Werke und Medien | Werke mit Bildern (bis 10, Titelbild, Reihenfolge, Bildbeschreibung), Metadaten (Disziplin, Jahr, Material, Tags), Sichtbarkeit Draft/Public/Private, Veröffentlichungsdatum, Freundes-Link mit Ablauf und Widerruf, Studio und öffentliche Werkseite. **EXIF- und GPS-Daten aus Uploads entfernen, Medienspeicher als Auftragsverarbeiter erfassen** | erledigt |
| 3b Galerie und Werkseiten nach Mockup | Discover als Startseite (Raster ohne Zuschnitt, Filter nach Disziplin, Suche, Jahr, Sortierung, „Mehr laden“), Werkseite mit Zoom-Betrachter (Tasten, Doppelklick, Zwei-Finger-Zoom, Vollbild), Lizenz und Maße, Bildbeschreibungen mit Hinweis auf fehlende Texte, Anzeige-Einstellungen (Farbmodus, weniger Bewegung, Textgröße, Kontrast). Mockups: Discover (ohne Sammlungen, Themen und erweiterte Filter), Werk Bild, Mobile-Image (der Betrachter ist responsiv), Preferences | erledigt |
| 3c Audio | Audio-Werke: Upload von MP3 und WAV (bis 100 MB) mit Prüfung am Inhalt und **Entfernen aller Tags und Metadaten**, Genre, Credits, Transkript, barrierefreier Player (Tastatur, Suchregler mit Zeitansage, ±10 s, Lautstärke, Tempo), Mini-Player beim Stöbern, Vorschau auf Discover und Profil, Auslieferung mit Range-Anfragen. Mockups: Werk Musik, Mobile mit Mini-Player | erledigt |
| 3d Upload-Assistent | Vier Schritte (Medium, Dateien, Details, Sichtbarkeit) unter `/studio/works/new`, Entwurf nach Schritt 1 (jederzeit verlassen und fortsetzen), Vorlagen je Medium, Mehrfach-Upload mit Status je Datei und Gesamtbalken, Reihenfolge per Ziehen oder Schaltflächen, Bildbeschreibungen, Lizenz, Vorschau und Checkliste (Pflicht und Empfehlung), „Nur mit Link“ mit Ablauf. Mockups: Upload, Upload-Files, Upload-Publish | erledigt |
| 4 Sammlungen und Projekte | Sammlungen und Serien (Reihenfolge, Sichtbarkeit mit Datum, Freundes-Link), Serien-Navigation „Vorheriges und Nächstes“ auf den Werken, Highlights (bis zu drei) auf dem Profil, Favoriten und Folgen (privat, ohne Zähler), Seite „Favorites“ mit Neuem von gefolgten Künstlern. Mockups: Collection, Project, Profil (Highlights, Serien) | erledigt |
| 5 Kommentare und Kontakt | Profil- und Werkkommentare, Antworten, Moderation, Melden, Anfrageformular, Teilen und Einbetten. **Keine IP-Speicherung, Anonymisierung bei Kontolöschung, Meldeverfahren.** Mockup: Werk (Bild) unterer Teil, Studio Kommentare und Anfragen. Gebaut: Kommentare, Moderation, Meldungen, Anfragen, Teilen; **Einbetten bewusst später** | erledigt |
| 6 Studio-Abschluss | Dashboard mit Statistiken ohne Tracking, Konto löschen, Datenexport. **Löschkonzept mit automatischen Aufräumjobs, Auskunft und Export, MFA für Admin-Konten, Protokoll sicherheitsrelevanter Ereignisse.** Mockup: Studio-Stats. **Gebaut:** Übersicht, Konto löschen, Datenexport, Aufräumjob. Außerdem: MFA (TOTP) mit Pflicht für Admin-Endpunkte, Sicherheitsprotokoll, Speichergrenze je Profil, ZIP-Export der Dateien. **Offen:** Aufräumen von Waisen-Medien nach Fehlern | weitgehend erledigt |
| 7 Entdecken (erweitert) | Erweiterte Filter (Stil, Thema, Farbe, Stimmung, Verfügbarkeit), kuratierte Sammlungen, Themenseiten, neue Werke. **Keine Tracker, keine personalisierte Auswertung.** Mockup: Discover (More filters, Curated collections) | geplant |
| 7b Benachrichtigungen | Glocke in der Kopfzeile mit Liste im Konto: neue Kommentare, Antworten, Anfragen und Folgen, als gelesen markieren, je Art abschaltbar. Keine Zähler über andere Nutzer, keine Auswertung des Verhaltens, E-Mail nur nach eigener Wahl. Mockup: Kopfzeile mit Glocke (Mockups nach Konzept). Entscheidung vom 8.12.2026: **Marketplace gibt es vorerst nicht** | geplant |
| 8 Deployment-Bereitschaft | Produktionskonfiguration, Backups, Monitoring, Audits. **TLS, AVV, finale Rechtstexte, Consent-Entscheidung, Wiederherstellungstest, Incident-Prozess, Sicherheitsprüfung, Datenschutz-Folgenabschätzung prüfen** | geplant |
| später: weitere Sprachen | Deutsche Fassung (Umschalter, `/de/...`, Mailvorlagen pro Sprache, Rechtstexte), siehe Abschnitt 7 | offen |

## 2. Datenschutz-Querschnitt

Status: **erfüllt**, **teilweise**, **offen** (bezogen auf den heutigen Code).

### 2.1 Verantwortliche und Dienstleister (Checkliste 1)

| Anforderung | Status | Plan |
|---|---|---|
| Verantwortlichen bestimmen | offen | Betreiber (Person oder Firma) festlegen, Voraussetzung für Impressum und Datenschutzerklärung. Phase 8, Entscheidung früher. |
| Auftragsverarbeiter erfassen | offen | Siehe Abschnitt 4. Liste wächst mit den Hosting-Entscheidungen. |
| AVV mit jedem Dienstleister | offen | Vor dem Livegang abschließen (Hoster, E-Mail-Dienst, Objektspeicher, Backup-Ziel). Phase 8. |
| Drittlandübermittlung prüfen | offen | Besonders bei US-Anbietern (z. B. Cloudflare R2). Standardvertragsklauseln dokumentieren oder EU-Anbieter bevorzugen. Phase 8. |
| Verzeichnis von Verarbeitungstätigkeiten (Art. 30) | teilweise | Entwurf unter `docs/datenschutz/verarbeitungsverzeichnis.md`, wird mit jeder Phase ergänzt. |

### 2.2 Datenminimierung und Zweckbindung (Checkliste 2)

| Anforderung | Status | Plan |
|---|---|---|
| Keine Pflichtfelder ohne Zweck | erfüllt | Registrierung fragt nur Künstlername, Benutzername, E-Mail, Passwort und Zustimmung ab. Bei neuen Feldern jeweils Zweck prüfen. |
| Keine unnötige Speicherung von IP, Standort, Geräte-ID | erfüllt | Die IP wird nur flüchtig im Arbeitsspeicher für das Rate Limiting genutzt. Gespeichert wird je Sitzung nur der User-Agent (für die Geräteliste). |
| Server-Logs trennen und begrenzen | offen | Log-Inhalte und Aufbewahrungsdauer festlegen (z. B. 14 bis 30 Tage, keine Passwörter, Tokens oder Mailinhalte). Phase 8. |
| Löschfristen je Datenkategorie, automatisiert | offen | Vorschlag in Abschnitt 5. Aufräumjobs in Phase 6. |
| Pseudonymisierung, Verschlüsselung | teilweise | Passwörter und Refresh-Tokens liegen nur als Hash vor, Freundes-Links ebenso. Verschlüsselung ruhender Daten über den Hoster (Phase 8). |
| Need-to-know-Zugriff | erfüllt | Besitzer-Prüfung und Rollen sind umgesetzt, Sichtbarkeit wird zentral durchgesetzt (Phase 3). |
| EXIF/GPS aus hochgeladenen Bildern entfernen | erfüllt | Umgesetzt für Profilbilder (Phase 2): Bilder werden neu kodiert, Original wird nicht gespeichert. Gilt auch für Werkbilder (Phase 3). |

### 2.3 Rechtsgrundlagen (Checkliste 3)

| Funktion | Rechtsgrundlage | Hinweis |
|---|---|---|
| Registrierung, Login, Konto, Werke und Profil veröffentlichen | Vertrag (Art. 6 Abs. 1 lit. b) | Nutzungsvertrag zwischen Plattform und Künstler |
| Kommentare schreiben | Vertrag bzw. berechtigtes Interesse | In der Datenschutzerklärung beschreiben, wer Kommentare sieht |
| Sicherheit, Rate Limiting, Missbrauchsschutz | Berechtigtes Interesse (Art. 6 Abs. 1 lit. f) | Interessenabwägung kurz dokumentieren |
| Systemmails (Bestätigung, Passwort) | Vertrag | Keine Werbung in Systemmails |
| Newsletter, Statistik, Marketing | Einwilligung | Aktuell **nicht vorgesehen**. Falls später doch: Opt-in, nachweisbar, widerrufbar. |

### 2.4 Informationspflichten (Checkliste 4)

| Anforderung | Status | Plan |
|---|---|---|
| Datenschutzerklärung mit allen Pflichtangaben | offen (Platzhalterseite) | Inhalte stehen in der Checkliste Abschnitt 4. Entwurf in Phase 8, aber Gliederung schon in Phase 2 anlegen. |
| Hinweis bei der Registrierung | teilweise | Link zur Datenschutzerklärung ist im Formular. Zusätzlich kurz nennen, dass Profil und Werke **öffentlich** sind. |
| Hinweis auf Beschwerderecht, Rechte, Speicherdauer | offen | Teil der Datenschutzerklärung. |

### 2.5 Cookies, lokaler Speicher und Consent (Checkliste 5)

Heutige Zugriffe auf das Endgerät (alle technisch notwendig oder vom Nutzer gewünscht, daher ohne Einwilligung nach § 25 Abs. 2 TDDDG):

| Eintrag | Art | Zweck | Bewertung |
|---|---|---|---|
| `athena_at` (bzw. `__Host-athena_at`) | Cookie, HttpOnly | Anmeldung | notwendig |
| `athena_rt` (bzw. `__Secure-athena_rt`) | Cookie, HttpOnly | Sitzung erneuern | notwendig |
| `athena_csrf` | Cookie, HttpOnly | Schutz vor CSRF | notwendig |
| `athena-theme` | localStorage | gewählter Farbmodus | vom Nutzer gewünschte Funktion |
| `athena-prefs` | localStorage | Anzeige-Einstellungen (weniger Bewegung, Textgröße, mehr Kontrast) | vom Nutzer gewünschte Funktion, bleibt im Browser |
| `athena-session-hint` | localStorage | „war angemeldet" (spart Anfragen) | notwendig, enthält kein Geheimnis |
| `i18n_redirected` | Cookie | Sprachwahl des i18n-Moduls | **entfernt** (Phase 1.8): keine Spracherkennung per Cookie, die Sprache soll künftig in der Adresse stehen |

Weitere Punkte:

- **Keine Drittanbieter-Einbindungen**: Schriften sind selbst gehostet, es gibt keine Analyse, kein Tracking, keine Werbung. Damit ist **kein Cookie-Banner nötig**, solange das so bleibt.
- Regel für die Zukunft: Jede neue Einbindung (Analyse, Einbettung von Videos, externe Schriften, Karten) braucht vorher eine Bewertung. Externe Medien (YouTube, SoundCloud-Einbettungen bei externen Links) erst nach Klick laden.
- Falls doch einwilligungspflichtige Dienste kommen: gleichwertige Schaltflächen „Alle akzeptieren", „Alle ablehnen", „Einstellungen", dauerhafter Link zu den Einstellungen, Consent-Protokoll (Zeitpunkt, Version, Auswahl).

### 2.6 Technische Sicherheit (Checkliste 6, Art. 32)

| Anforderung | Status | Plan |
|---|---|---|
| TLS überall | offen | Produktion mit HTTPS, HSTS, Cookie-Präfixe `__Host-`/`__Secure-` sind vorbereitet (`COOKIE_SECURE`). Phase 8. |
| Sichere Passwort-Speicherung | teilweise | Identity speichert gesalzene PBKDF2-Hashes (Standard 100.000 Iterationen). Iterationszahl gegen aktuelle Empfehlungen (OWASP) prüfen und gegebenenfalls erhöhen oder auf Argon2id umstellen. Phase 2. |
| MFA für Admin-Konten (und optional Nutzer) | erledigt | TOTP über Identity mit 10 Wiederherstellungscodes. Admin-Endpunkte verlangen aktives MFA, für Nutzer freiwillig (Konto-Seite). |
| Rollen und minimale Rechte | erfüllt | Rollen `User`/`Admin`, Besitzer-Prüfung. |
| Eingabevalidierung, XSS, CSRF | erfüllt/teilweise | Validierung, CSRF-Schutz und Cookie-Attribute sind umgesetzt, Kommentare werden nur als Text ausgegeben (Phase 5). Content-Security-Policy in Phase 8. |
| Sichere Sessions, kurze Laufzeiten | erfüllt | Access Token 15 Minuten, Refresh-Rotation, Widerruf wirkt sofort, Höchstdauer 90 Tage. |
| Updates, Dependency-Scans, Pentest | teilweise | CI listet bekannte Schwachstellen. Regelmäßiger Rhythmus und Sicherheitsprüfung (ASVS-Liste) in Phase 8. |
| Backups, Wiederherstellungstest | offen | Phase 8, inklusive Aufbewahrungsdauer (siehe Löschkonzept). |
| Protokoll sicherheitsrelevanter Ereignisse | erledigt | Tabelle audit_events (Passwort/E-Mail geändert, MFA an/aus, Konto gelöscht, Meldung bearbeitet), 365 Tage Aufbewahrung, nur für Admins unter /admin/audit. Zuvor: Wiederverwendete Refresh-Tokens werden geloggt. Zusätzlich Audit-Protokoll für Admin-Aktionen, Passwortänderungen und Sperren (ohne unnötige personenbezogene Daten). Phase 6. |
| Vorfallreaktion (Meldung binnen 72 Stunden) | offen | Kurzer Prozess als Dokument, Kontaktweg zur Aufsichtsbehörde. Phase 8. |
| Datenschutz-Folgenabschätzung (Art. 35) | offen | Einschätzung dokumentieren. Bei einer Plattform ohne Profiling, Tracking oder sensible Daten voraussichtlich nicht erforderlich, die Begründung gehört trotzdem ins Dokument. Phase 8. |

### 2.7 Betroffenenrechte (Checkliste 7)

| Recht | Status | Plan |
|---|---|---|
| Auskunft und Datenübertragbarkeit | offen | JSON-Export aller eigenen Daten im Konto (Profil, Werke, Sammlungen, Kommentare, Sitzungen) mit Download der Medien. Phase 6. |
| Berichtigung | teilweise | E-Mail und Passwort änderbar. Profil in Phase 2, Werke in Phase 3 (bearbeiten, löschen). |
| Löschung | offen | „Konto löschen" mit Neu-Eingabe des Passworts: Konto, Profil, Werke, Sammlungen, Medien (inklusive Objektspeicher) werden gelöscht, Kommentare auf fremden Seiten anonymisiert („Gelöschter Nutzer"). Backups laufen nach der festgelegten Frist aus. Phase 6. |
| Widerspruch und Widerruf | erfüllt (derzeit gegenstandslos) | Es gibt keine einwilligungsbasierte Verarbeitung. Kontaktweg in der Datenschutzerklärung. |
| Beschwerderecht | offen | Hinweis in der Datenschutzerklärung. |
| Identitätsprüfung ohne Zusatzdaten | erfüllt | Anfragen laufen über das angemeldete Konto bzw. die bestätigte E-Mail. |
| Reaktionsfrist (ein Monat) | offen | Interne Anlaufstelle und Prozess festlegen, Phase 8. |

### 2.8 Pflichtseiten und Dokumentation (Checkliste 8)

| Anforderung | Status | Plan |
|---|---|---|
| Impressum (§ 5 DDG) | teilweise | Seite `/imprint` und Footer mit Links zu Imprint, Privacy und Terms auf jeder Seite sind da (Platzhaltertext). Inhalt nach Klärung des Betreibers. |
| Datenschutzerklärung | offen (Platzhalter) | Siehe 2.4. |
| Nutzungsbedingungen | offen (Platzhalter) | Phase 8, zusammen mit Regeln für Inhalte, Urheberrecht, Meldeverfahren (DSA). |
| Dauerhafter Link zu Cookie-/Consent-Einstellungen | nicht nötig | Nur nötig, falls später einwilligungspflichtige Dienste kommen. |
| AVV, TOMs, Löschkonzept, Risikobewertung versionieren | offen | Ablage unter `docs/datenschutz/` im Repo (Dokumente versioniert, ohne Geheimnisse). |
| Dokumentation bei Änderungen aktualisieren | offen | Regel: Pull Requests, die Daten, Dienste oder Cookies ändern, aktualisieren `docs/datenschutz/`. |

## 3. Sofort umsetzbar (kleine Aufgaben, Phase 2)

1. Erledigt in Phase 1.8: Das Cookie `i18n_redirected` ist abgeschaltet.
2. Erledigt in Phase 2: Footer mit Links zu Imprint, Privacy und Terms auf jeder Seite, Seite `/imprint` als Platzhalter.
3. Erledigt in Phase 2: Hinweis im Registrierungsformular, dass Profil und Werke öffentlich sind.
4. Passwort-Hash-Iterationen prüfen (Messung auf dem Zielsystem, Ziel: moderat unter 0,5 s pro Login).
5. Erledigt in Phase 2: `docs/datenschutz/verarbeitungsverzeichnis.md` angelegt (wird mit jeder Phase ergänzt).

## 4. Dienstleister (Auftragsverarbeiter), vorläufig

Noch nichts entschieden, es wird lokal entwickelt. Jeder Eintrag braucht vor dem Livegang einen AVV und eine Prüfung der Drittlandübermittlung.

| Zweck | Kandidat | Offene Frage |
|---|---|---|
| Hosting (Server, Datenbank) | offen | EU-Standort, AVV |
| Objektspeicher für Medien | Cloudflare R2 oder anderer S3-kompatibler Anbieter | Standort, Drittlandübermittlung (R2) |
| E-Mail-Versand | offen | EU-Anbieter bevorzugen, AVV |
| Backups | offen | Verschlüsselung, Aufbewahrung |
| CI/Code (GitHub) | GitHub | Enthält keine Nutzerdaten, kein AVV für Nutzerdaten nötig. Keine echten Daten in Tests oder Logs. |

## 5. Datenkategorien und Löschfristen (Vorschlag zur Freigabe)

| Daten | Zweck | Löschfrist |
|---|---|---|
| Konto (E-Mail, Passwort-Hash, Zustimmung mit Zeitpunkt) | Anmeldung | bis zur Kontolöschung |
| Unbestätigte Konten | Registrierung | nach 7 Tagen automatisch |
| Profil, Werke, Sammlungen, Medien | Kernfunktion | bis zur Löschung durch den Nutzer oder die Kontolöschung; als gelöscht markierte Werke endgültig nach 30 Tagen |
| Kommentare | Interaktion | bis zur Löschung; bei Kontolöschung des Autors anonymisiert |
| Refresh-Tokens und Sitzungen | Anmeldung | abgelaufene und widerrufene nach 30 Tagen |
| Freundes-Links | Teilen | bis zum Widerruf oder Ablauf (Standard-Ablauf in Phase 4 festlegen) |
| Server-Logs | Sicherheit, Fehlersuche | 14 bis 30 Tage, ohne Passwörter, Tokens und Mailinhalte |
| Backups | Wiederherstellung | z. B. 30 Tage Rotation, gelöschte Konten laufen so aus |
| Meldungen (Inhalte melden) | Moderation | nach Abschluss und Frist (z. B. 6 Monate) |

## 6. Offene Entscheidungen zum Datenschutz

1. **Wer ist der Betreiber?** (Privatperson, Verein, Firma) Das bestimmt Impressum, Datenschutzerklärung und Verträge.
2. **Hoster und Region**: Ziel EU. Bestimmt Drittlandfragen und AVV.
3. **Objektspeicher**: R2 (US-Anbieter) oder EU-Alternative.
4. **E-Mail-Dienst**: EU-Anbieter mit AVV.
5. **Admin-MFA** verpflichtend (Empfehlung: ja).
6. **Aufbewahrungsfristen** aus Abschnitt 5 bestätigen oder ändern.
7. **Altersgrenze**: Ab welchem Alter dürfen Nutzer ein Konto anlegen (in der Regel 16 Jahre, sonst Zustimmung der Eltern)? In die Nutzungsbedingungen aufnehmen.
8. **Rechtliche Prüfung** der finalen Texte (Datenschutzerklärung, Impressum, Nutzungsbedingungen) vor dem Livegang.
9. **Sprache der Rechtstexte:** Wenn Nutzer in Deutschland angesprochen werden, sollten Impressum und Datenschutzerklärung auch auf Deutsch vorliegen, selbst bei englischer Oberfläche. Ob eine englische Fassung genügt, klärt die rechtliche Prüfung. Das bestimmt den Zeitpunkt der deutschen Fassung.

## 7. Sprachen (Stand: nur Englisch)

Seit Phase 1.8 sind Oberfläche, API-Meldungen und Systemmails ausschließlich Englisch. Weitere Sprachen sind vorbereitet und kommen später, ohne dass bestehende englische Adressen sich ändern.

**Schon heute so gebaut, damit Sprachen später nur Zusatzarbeit sind:**

- Alle Oberflächentexte stehen als Schlüssel in `web/i18n/locales/en.json`. Neue Sprachen kommen als weitere Datei dazu.
- i18n ist auf `prefix_except_default` gestellt: Englisch liegt unter `/` (zum Beispiel `/login`), eine weitere Sprache später unter einem Präfix (`/de/login`). Kein Sprach-Cookie, `detectBrowserLanguage` ist aus.
- Adress-Namen sind Englisch. Reservierte Benutzernamen enthalten `de` und `en`.
- Jede Fehlerantwort der API trägt einen stabilen `code` (`invalid_credentials`, `csrf_invalid`, `invalid_link`, `rate_limited` …). Clients verlassen sich nie auf den Titel.
- Disziplinen und Metadatenfelder laufen über Übersetzungsschlüssel (`NameKey`, `LabelKey`).

**Regel für alle weiteren Phasen:** kein Text im Code ohne Übersetzungsschlüssel, keine Logik, die an Wortlauten hängt.

**Vorgemerkt für die deutsche Fassung (Empfehlungen):**

1. Sprachumschalter in Header und Footer (echte Schaltfläche, `lang`-Attribut je Sprache), `hreflang`, `<html lang>` und `og:locale` je Sprache, Links über `localePath`.
2. Fehlercodes mit Parametern (zum Beispiel Mindestlänge) und Übersetzung im Frontend.
3. Neue Spalte `users.preferred_locale`, Systemmails in der Sprache des Empfängers (Vorlagen pro Sprache), Spracheinstellung im Konto.
4. Gleichheitsprüfung der Übersetzungsdateien (gleiche Schlüssel und Platzhalter), ESLint-Regel gegen fest eingebauten Text, E2E-Durchläufe in beiden Sprachen.
5. Rechtstexte in beiden Sprachen (siehe offene Entscheidung 9).

## 8. Phase 3: Stand und Entscheidungen

Umgesetzt (Bilder-Werke): Modul `Features/Works`, Tabellen `creative_works`, `work_images`, `work_share_links`; Endpunkte unter `/api/me/works`, `/api/profiles/{name}/works`, `/api/shared/{token}`; Studio `/studio/works`, öffentliche Seiten `/@name/slug` und `/s/{token}`.

- **Sichtbarkeit** wird bei jeder Abfrage ausgewertet (kein Hintergrundjob): öffentlich ist ein Werk bei `Public` oder bei `Draft` mit erreichtem `publish_at`. Ein Veröffentlichungsdatum gibt es nur bei Entwürfen (CHECK-Constraint) und muss in der Zukunft liegen.
- **Freundes-Link:** 32 Zufallsbytes, in der Datenbank nur der SHA-256-Hash. Das Token wird einmal beim Erzeugen angezeigt, ein neuer Link widerruft den alten, optional läuft er nach 1 bis 365 Tagen ab. Antwort mit `no-store`, `X-Robots-Tag: noindex` und `Referrer-Policy: no-referrer`. Nur ansehen, keine Kommentare.
- **Löschen** ist weich (`deleted_at`), Freundes-Links werden dabei widerrufen. Die endgültige Entfernung nach 30 Tagen samt Bilddateien folgt mit den Aufräumjobs (Phase 6).
- **Metadaten vereinfacht:** statt je Medientyp definierter Felder (Entscheidung E8 offen) gibt es Disziplin, Jahr, Material oder Technik (Freitext) und Tags. Audio hat zusätzlich Genre und Credits (3c); weitere Medientypen mit eigenen Feldern folgen später.

Bewusste Lücken, später zu schließen:

1. **Bild-URLs sind unauffindbar, aber nicht zugriffsgeschützt.** Bilder privater Werke sind über ihre URL (eindeutige Id) abrufbar, wer die URL kennt, sieht das Bild. Strenger wird es mit signierten URLs beim Wechsel auf den Objektspeicher (Phase 8).
2. **Tokens in Logs:** `/api/shared/{token}` und `/s/{token}` stehen in Request-Logs und Proxy-Zugriffsprotokollen. Vor dem Betrieb Pfad im Log maskieren oder Token per Header übergeben.
3. Keine Rate Limits auf Werk- und Upload-Endpunkte (Phase 8).
4. Medientypen mit eigenen Metadatenfeldern (über Audio hinaus).

## 9. Mockups umsetzen

Die Mockups (15 Artboards, Leinwand „ATHENA Mockups Kunstplattform") sind die Vorlage für die Oberfläche. Jede Phase setzt die zugehörigen Artboards um und prüft sie wie bisher (Playwright, axe in Dark und Light, Stylelint ohne Hex-Werte außerhalb der Tokens).

| Artboard | Phase |
|---|---|
| Discover (Raster, Filter) | 3b, erweiterte Filter und Sammlungen in 7 |
| Werk: Bild, Malerei, Digital | 3b (Betrachter, Metadaten), Prozess und Timelapse später |
| Preferences, Mobile-Image | 3b |
| Werk: Musik, Mobile mit Mini-Player | 3c |
| Upload, Upload-Files, Upload-Publish | 3d |
| Collection, Project, Profil (Highlights, Serien, Folgen) | 4 |
| Werk unten (Teilen, Einbetten, Anfrage, Kommentare) | 5 |
| Studio-Stats | 6 |

Regeln für die Umsetzung: Farben nur über Tokens, Bilder nie beschneiden (Raster ohne feste Seitenverhältnisse), Text auf Bildern nur mit Scrim, alle Bedienelemente per Tastatur, mindestens 44 px Zielgröße, nichts startet automatisch, Bewegung folgt der Systemeinstellung. Wo ein Mockup Beispieldaten zeigt (Statistiken, Preise), bleiben sie Platzhalter, bis die Daten echt sind.

## 10. Phase 3b: Stand

Umgesetzt: `GET /api/works` (öffentliche Werke aller Künstler, Filter `discipline`, `year`, `q`, `sort`, Blättern mit `offset` und `limit`, nur aktive Konten, die Suchzeichen `%` und `_` sind keine Platzhalter), Lizenz (acht feste Kennungen) und Maße am Werk, Discover als Startseite (Filter stehen in der Adresse und funktionieren auch serverseitig), Raster ohne Zuschnitt, Zoom-Betrachter, Seite `/preferences`, Systemstatus unter `/status`.

Bewusst offen (kommt mit den genannten Phasen): kuratierte Sammlungen und Themen (4, 7), Filter nach Stil, Farbe, Stimmung und Verfügbarkeit (7), Suche in Tags und Künstlernamen (7), Serien-Navigation und Prozessansichten (4).

## 11. Phase 3c: Stand

Umgesetzt: Werke haben eine Art (`Image` oder `Audio`, nach dem Anlegen nicht änderbar). Audio-Werke haben Genre, Credits (eine Zeile je Eintrag, „Rolle: Name“), Transkript (reiner Text, bis 20.000 Zeichen), eine Audiodatei und Cover-Bilder. Endpunkte: `POST` und `DELETE /api/me/works/{id}/audio`; die Dateien liegen unter `/api/media/profiles/<profil>/<asset>/audio.mp3|wav` und werden mit Range-Unterstützung ausgeliefert (Vor- und Zurückspulen).

- **Datenschutz:** MP3: ID3v2, ID3v1 und APE-Tags werden nicht übernommen, es bleiben nur die geprüften Frames. WAV: nur `fmt ` und `data` bleiben, alle anderen Blöcke (LIST/INFO, bext, ID3) entfallen. Das Format wird am Inhalt erkannt, nie am Dateinamen. Die Dauer wird beim Upload berechnet.
- **Veröffentlichen:** Ein Audio-Werk kann erst öffentlich werden, wenn die Datei hochgeladen ist. Wird die Datei entfernt, wird ein öffentliches Werk wieder zum Entwurf.
- **Player:** Ein einziges Audio-Element für die ganze Anwendung, deshalb läuft die Wiedergabe beim Navigieren im Mini-Player weiter. Nichts startet von selbst. Der Mini-Player erscheint erst nach einem Klick auf Play.

Bewusst offen: Wellenform, Titelliste mit Vor und Zurück (kommt mit Serien in Phase 4), Untertitel für Video, Medientypen mit eigenen Metadatenfeldern über Genre und Credits hinaus, Dateien anderer Formate (FLAC, OGG, AAC; bräuchten Neu-Kodierung).

Bekannte Lücken: Audio-URLs privater Werke sind wie Bild-URLs nicht zugriffsgeschützt (siehe Abschnitt 8). Audio-Dateien belegen viel Speicher; vor dem Betrieb Grenzen je Nutzer und Aufräumregeln festlegen (Phase 6 und 8).

## 12. Phase 3d: Stand

Der Assistent liegt unter `/studio/works/new`; der Fortschritt steht in der Adresse (`?work=<id>&step=files|details|visibility`), ein Neuladen verliert nichts. Das Bearbeiten bestehender Werke bleibt auf `/studio/works/<id>`.

- **Entwurf nach Schritt 1:** Er heißt zunächst „Untitled work“. Damit die Adresse nicht so heißt, folgt der Slug dem Titel, solange das Werk nie öffentlich oder geplant war (`has_been_public`, Migration setzt es für bestehende öffentliche und geplante Werke). Danach bleibt die Adresse stabil.
- **Vorlagen:** Fotografie, Malerei, Digitale Kunst, Musik und „Anderes Werk“ wählen Art und Disziplin vor und bestimmen die Felder im Schritt „Details“ (Technik, Maße, Software, Genre, Credits, Transkript).
- **Dateien:** mehrere auf einmal, eine nach der anderen. Je Datei Status (Wartend, Lädt, Fertig, Fehler mit Grund), insgesamt ein Fortschrittsbalken. Fehlerhafte Dateien stoppen die anderen nicht. Das erste Bild ist das Titelbild.
- **Checkliste:** Pflicht sind Titel, Bild (Bildwerk) oder Audiodatei (Audiowerk). Empfohlen sind Bildbeschreibungen, Transkript und Titelbild beim Audiowerk. Der Status steht immer als Text da, nie nur als Farbe.
- **Sichtbarkeit:** Entwurf (mit Datum), Öffentlich, Nur mit Link (technisch privat plus Freundes-Link, Gültigkeit wählbar) und Privat.

Bewusst offen: Wasserzeichen und „Downloads erlauben“ (brauchen eigene Bildverarbeitung und Rechtefragen), Serien und „jede Datei ein eigenes Werk“ (Phase 4), Kommentar- und Anfrage-Schalter (Phase 5), Fortschritt in Bytes (der Upload läuft über `fetch`; angezeigt wird der Fortschritt je Datei), Einfügen aus der Zwischenablage. Liegengebliebene Entwürfe („Untitled work“) sammeln sich an; ein Aufräumen kommt mit den Löschregeln in Phase 6.

## 13. Phase 4: Stand und Entscheidungen

- **Sammlung und Serie** sind dieselbe Tabelle (`work_collections`, Art `Collection` oder `Series`). Eine Sammlung ist eine freie Auswahl (ein Werk kann in vielen sein). Eine Serie ist eine feste Reihe: ein Werk gehört höchstens zu einer Serie, ihre Werke zeigen „Vorheriges“ und „Nächstes“ (es zählen nur öffentliche Werke). Beide liegen unter `/@name/c/<slug>`; deshalb ist der Werk-Slug `c` reserviert.
- **Sichtbarkeit:** wie bei Werken (Entwurf mit Datum, Öffentlich, Privat). Besucher sehen nur die öffentlichen Werke darin, leere Sammlungen stehen nicht in Listen.
- **Freundes-Link für Sammlungen** (Entscheidung für „Standard-Ablauf festlegen“): gleiche Technik wie bei Werken (Hash, einmal angezeigt, Ablauf 1 bis 365 Tage, widerrufbar, `noindex`, kein Referrer). Der Link zeigt die Sammlung **mit ihren privaten Werken** (Entwürfe nicht) und öffnet jedes Werk unter `/sc/<token>/<slug>`. Wer eine Sammlung teilt, teilt damit bewusst die privaten Werke darin; das steht im Studio dabei.
- **Highlights:** bis zu drei Werke je Profil (`featured_order` 1 bis 3, je Profil eindeutig), im Werke-Editor ein- und ausschaltbar, auf dem Profil zuerst gezeigt.
- **Favoriten und Folgen** sind privat: nur der Nutzer sieht seine Listen, Künstler erfahren nicht, wer ihr Werk gemerkt hat oder ihnen folgt, und es gibt keine Zähler. Gemerkt werden nur öffentliche Werke und Sammlungen. Die Seite `/favorites` fragt die öffentliche Liste mit `ids` und `authors`; was inzwischen nicht mehr öffentlich ist, fällt still heraus. Grenze: 500 Favoriten und 500 gefolgte Künstler je Nutzer.

Bewusst offen: Sammlungen anderer Künstler kuratieren (Kuratoren-Konten und Redaktions-Sammlungen auf Discover), Projektseiten mit frei gesetzten Textblöcken zwischen den Werken, Benachrichtigungen über neue Werke, Titelbild einer Sammlung frei wählen (es ist das erste Werk mit Bild).

## 14. Phase 5: Stand und Entscheidungen

- **Kommentare** gibt es auf Profilen und Werken (Tabelle `comments`; `profile_id` ist immer das Profil, dem das Ziel gehört, `work_id` ist leer bei Profilkommentaren). Schreiben dürfen angemeldete Nutzer (die E-Mail ist beim Login schon bestätigt), lesen darf jeder. Antworten gehen **eine Ebene** tief. Text: nur Text, 1 bis 2000 Zeichen, keine IP-Speicherung. Grenze: 10 Kommentare je Minute und Nutzer. Über einen Freundes-Link wird nicht kommentiert (die Seiten zeigen den Bereich nicht).
- **Der Künstler** schaltet Kommentare im Profil ein oder aus (`comments_enabled`), blendet einzelne aus (nur er sieht sie dann), oder löscht sie. Der Autor bearbeitet (Markierung „edited“) und löscht seine eigenen. Gelöscht heißt: Text weg. Eine gelöschte Hauptantwort bleibt als Platzhalter nur, solange sie sichtbare Antworten hat.
- **Posteingang** (`/studio/inbox`): neue Kommentare (eigene zählen nie als neu) und Anfragen mit „neu“-Markierung; Öffnen der Seite markiert die Kommentare als gesehen.
- **Melden:** jeder angemeldete Nutzer kann einen sichtbaren fremden Kommentar melden (ein Grund bis 500 Zeichen, je Nutzer einmal). Der Admin sieht die offenen Meldungen unter `/admin/reports` und entscheidet: ausblenden, löschen oder verwerfen. Der erste Admin wird weiter von Hand vergeben (offen aus Phase 1).
- **Anfragen** (`inquiries`): Besucher ohne Konto schreiben Art (Kauf, Auftrag, Zusammenarbeit, Sonstiges), Name, E-Mail und Nachricht, optional mit Bezug auf ein öffentliches Werk. Die Nachricht geht per Mail an die Konto-Adresse des Künstlers und liegt im Posteingang. Die Absender-Adresse sieht nur der Künstler. Schutz: Honeypot-Feld (Bots bekommen scheinbar Erfolg, nichts wird gespeichert), 5 Anfragen je 10 Minuten und IP. Ein Mailfehler verliert die Anfrage nicht.
- **Teilen:** Schaltfläche auf Profil und Werk; auf dem Handy öffnet sie das Teilen-Menü, sonst wird der öffentliche Link kopiert. Privates wird nie hier geteilt, dafür gibt es den Freundes-Link im Studio.
- **Einbetten (iframe) ist nicht gebaut.** Es braucht eine eigene Einbettungsseite und gelockerte Header-Regeln (frame-ancestors) und kommt, wenn jemand es braucht.
- Die Grenzen sind einstellbar: `Athena:RateLimits:CommentsPerMinute` und `InquiriesPer10Minutes`. Die Ratenbegrenzung läuft jetzt nach der Anmeldung, damit die Kommentar-Grenze je Nutzer greift.

Bewusst offen: Benachrichtigung des Künstlers per Mail über neue Kommentare, Bearbeitungsfrist, Sperren von Nutzern, Anonymisierung der Kommentare bei Kontolöschung (heute löscht das Konto seine Kommentare mit; Entscheidung mit Phase 6).

## 15. Phase 6: Stand und Entscheidungen

- **Studio-Übersicht** (`/studio`): Zahlen zum eigenen Inhalt (Werke nach Status, Sammlungen, neue Kommentare und Anfragen, Speicherverbrauch). Bewusst **keine** Besuche, Aufrufe oder Favoriten-Zähler: ATHENA hat kein Tracking, und Favoriten sind privat. Das steht auch so auf der Seite.
- **Konto löschen** (`DELETE /api/me/account`, Seite `/account`): Passwort und Bestätigung nötig. Zuerst werden alle Mediendateien des Profils gelöscht, dann das Konto; Profil, Werke, Sammlungen, Favoriten, Folgen, Sitzungen und erhaltene Anfragen gehen per Kaskade. **Kommentare auf fremden Seiten bleiben anonymisiert** (`author_user_id` wird leer, Anzeige „Deleted user“). Eine Mail bestätigt die Löschung. Backups laufen nach der später festgelegten Frist aus (Phase 8).
- **Datenexport** (`GET /api/me/export`): eine JSON-Datei mit Konto, Sitzungen (ohne Tokens), Profil, Werken mit Dateiadressen, Sammlungen, Favoriten, Folgen, eigenen Kommentaren und erhaltenen Anfragen. Die Module liefern ihre Abschnitte über den Vertrag `IUserDataSource`; die Mediendateien selbst werden nicht eingepackt (die Adressen stehen drin). Passwort-Hashes sind nie enthalten.
- **Aufräumjob** (`DeletedWorksPurger`, einmal täglich und zwei Minuten nach dem Start): als gelöscht markierte Werke und Sammlungen verschwinden nach 30 Tagen endgültig mit ihren Dateien; leere, liegengebliebene Entwürfe „Untitled work“ ohne Bilder, Audio und Beschreibung nach 30 Tagen. Fristen: `Athena:Retention:DeletedDays` und `AbandonedDraftDays`.
- Neue Verträge: `IMediaCleanup` (Medien löschen, Verbrauch), `IUserDataSource` (Exportabschnitt). Neue Endpunkte: `GET /api/me/media/usage`.

**Nachgezogen:** MFA (TOTP), Sicherheitsprotokoll, Speichergrenze je Profil (Athena:Storage:MaxBytesPerProfile, Standard 2 GB), ZIP-Download der Dateien (GET /api/me/export/media). **Noch offen:** Löschung ungenutzter Medien (Waisen) nach Fehlern.
