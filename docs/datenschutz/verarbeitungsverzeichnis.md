# Verzeichnis von Verarbeitungstätigkeiten (Entwurf)

Stand: Phase 3. Lebendes Dokument nach Art. 30 DSGVO, wird mit jeder Phase ergänzt. Es ist eine Arbeitsgrundlage und keine Rechtsberatung. Der Verantwortliche steht noch nicht fest (siehe [../bauphasen.md](../bauphasen.md), Abschnitt 6).

Regel: Pull Requests, die Daten, Dienste oder Cookies ändern, aktualisieren dieses Dokument.

## 1. Konto und Anmeldung

| Feld | Inhalt |
|---|---|
| Zweck | Registrierung, Anmeldung, Sicherheit des Kontos |
| Rechtsgrundlage | Vertrag (Art. 6 Abs. 1 lit. b), Sicherheitsmaßnahmen: berechtigtes Interesse (lit. f) |
| Betroffene | Nutzer der Plattform |
| Datenkategorien | E-Mail-Adresse, Passwort-Hash, Zeitpunkt der Zustimmung zu den Bedingungen, Anmelde- und Sperrzähler, Rollen |
| Sitzungen | Hash des Refresh-Tokens, Beginn und letzte Nutzung der Sitzung, User-Agent (für die Geräteliste). Keine IP-Adresse gespeichert. |
| Empfänger | Hoster (Auftragsverarbeiter, offen), E-Mail-Dienst für Systemmails (offen) |
| Speicherdauer | bis zur Kontolöschung; unbestätigte Konten nach 7 Tagen (geplant), abgelaufene Sitzungen nach 30 Tagen (geplant) |
| Technische Maßnahmen | Passwort-Hashing (PBKDF2), HttpOnly-Cookies, CSRF-Schutz, Rate Limiting, Sperre nach Fehlversuchen |

## 2. Öffentliches Künstlerprofil

| Feld | Inhalt |
|---|---|
| Zweck | Darstellung der kreativen Identität (Kernfunktion der Plattform) |
| Rechtsgrundlage | Vertrag (Art. 6 Abs. 1 lit. b) |
| Betroffene | Künstler |
| Datenkategorien | Künstlername, Benutzername, Bio (Freitext), Disziplinen, externe Links, Profilbild, Banner, Einstellung „Kommentare erlauben" |
| Sichtbarkeit | öffentlich, sobald die E-Mail-Adresse bestätigt ist. Die E-Mail-Adresse wird nie angezeigt. |
| Empfänger | alle Besucher, Suchmaschinen (öffentliche Seite) |
| Speicherdauer | bis zur Kontolöschung oder Änderung durch den Nutzer |
| Hinweis | Nutzer entscheiden selbst, was sie in Bio und Links veröffentlichen. Im Registrierungsformular steht, dass das Profil öffentlich ist. |

## 3. Hochgeladene Bilder (Avatar, Banner)

| Feld | Inhalt |
|---|---|
| Zweck | Darstellung auf dem Profil |
| Rechtsgrundlage | Vertrag (Art. 6 Abs. 1 lit. b) |
| Datenminimierung | Das Original wird nicht gespeichert. Bilder werden neu kodiert (WebP): **EXIF-, GPS- und Kameradaten werden entfernt**. |
| Speicherort | lokal in der Entwicklung; später Objektspeicher (Auftragsverarbeiter, offen) |
| Speicherdauer | bis zum Ersetzen oder Entfernen durch den Nutzer, spätestens mit der Kontolöschung. Die Dateibereinigung bei Kontolöschung folgt in Phase 6. |

## 3a. Werke (Phase 3)

| Feld | Inhalt |
|---|---|
| Zweck | Präsentation der Werke (Kernfunktion der Plattform) |
| Rechtsgrundlage | Vertrag (Art. 6 Abs. 1 lit. b) |
| Datenkategorien | Titel, Beschreibung, Disziplin, Jahr, Material, Tags, Bilder samt Bildbeschreibung, Sichtbarkeit, Veröffentlichungsdatum |
| Datenminimierung | Bilder werden neu kodiert, EXIF-, GPS- und Kameradaten gehen verloren, das Original wird nicht gespeichert |
| Sichtbarkeit | Public: alle Besucher und Suchmaschinen. Draft und Private: nur der Besitzer. |
| Freundes-Link | Zufallstoken, gespeichert nur als Hash, widerrufbar, optional befristet, nicht indexierbar, kein Referrer. Wer den Link kennt, kann das Werk ansehen. |
| Lizenz und Maße | Angaben des Künstlers zum Werk, öffentlich sichtbar mit dem Werk |
| Speicherdauer | bis zum Löschen durch den Nutzer (weiches Löschen, endgültig nach 30 Tagen, Aufräumjob folgt in Phase 6) oder bis zur Kontolöschung |
| Offen | Bild-URLs privater Werke sind nicht zugriffsgeschützt (siehe bauphasen.md, Abschnitt 8). Tokens erscheinen in Zugriffsprotokollen. |

## 3b. Audio (Phase 3c)

| Feld | Inhalt |
|---|---|
| Zweck | Musik und Klangwerke präsentieren |
| Rechtsgrundlage | Vertrag (Art. 6 Abs. 1 lit. b) |
| Datenkategorien | Audiodatei, Dauer, Genre, Credits (Namen Mitwirkender als Freitext), Transkript |
| Datenminimierung | Tags und Metadaten der Datei (Name, Software, Ort, Kommentare, eingebettete Bilder) werden beim Upload entfernt. Credits nennt der Künstler selbst. |
| Empfänger | wie Werke: alle Besucher bei öffentlichen Werken, Personen mit Freundes-Link bei privaten |
| Speicherdauer | wie Werke; beim Entfernen oder Ersetzen wird die Datei sofort gelöscht |
| Hinweis | Der Player speichert nichts auf dem Gerät und sendet keine Wiedergabedaten. Statistiken zu Plays kommen erst in Phase 6, ohne Tracking. |

## 3c. Sammlungen, Serien, Favoriten und Folgen (Phase 4)

| Feld | Inhalt |
|---|---|
| Zweck | Werke ordnen und präsentieren (Sammlungen, Serien, Highlights); Nutzern erlauben, Werke und Künstler für sich zu merken |
| Rechtsgrundlage | Sammlungen, Serien, Highlights: Vertrag (Art. 6 Abs. 1 lit. b). Favoriten und Folgen: Vertrag (Funktion für den Nutzer) |
| Datenkategorien | Titel und Beschreibung der Sammlung, Zuordnung und Reihenfolge der Werke; je Favorit und Folge: Konto, Ziel und Zeitpunkt |
| Sichtbarkeit | Sammlungen wie Werke (öffentlich, privat, per Freundes-Link). Favoriten und Folgen sieht nur der Nutzer selbst; sie werden nie an Künstler oder Dritte ausgegeben, es gibt keine Zähler und keine Auswertung. |
| Freundes-Link | Token nur als Hash, widerrufbar, optional befristet. Zeigt auch private Werke der Sammlung. |
| Speicherdauer | bis zum Löschen durch den Nutzer; Favoriten und Folgen verschwinden mit dem Konto; Sammlungen mit dem Profil (weiches Löschen, Aufräumen in Phase 6) |

## 3d. Kommentare, Meldungen und Anfragen (Phase 5)

| Feld | Inhalt |
|---|---|
| Zweck | Austausch zwischen Nutzern und Künstlern (Kommentare); Schutz vor Missbrauch (Meldungen); Kontakt für Kauf, Auftrag oder Zusammenarbeit (Anfragen) |
| Rechtsgrundlage | Kommentare und Meldungen: Vertrag (Art. 6 Abs. 1 lit. b) und berechtigtes Interesse an Moderation (lit. f). Anfragen: Maßnahme auf Anfrage der betroffenen Person (lit. b), Absender ist keine Nutzerin und kein Nutzer |
| Datenkategorien | Kommentar: Autor (Konto), Text, Zeitpunkt, Ziel, Status; keine IP-Adresse. Meldung: Melder (Konto), Grund. Anfrage: Name, E-Mail-Adresse, Nachricht, Art, Zeitpunkt |
| Empfänger | Kommentare: öffentlich sichtbar (außer ausgeblendet). Anfragen: nur der Künstler (im Posteingang und per Mail). Meldungen: Admin |
| Speicherdauer | Kommentare und Meldungen bis zum Löschen oder bis zum Löschen des Kontos oder Profils. Anfragen bis der Künstler sie löscht oder sein Profil verschwindet. Aufräumfristen folgen in Phase 6 |
| Schutz | Ratenbegrenzung (Kommentare je Nutzer, Anfragen je IP, die IP wird dafür nur im Arbeitsspeicher gezählt), Honeypot gegen Bots, reiner Text (kein HTML) |

## 3e. Auskunft, Export, Löschung und Aufräumen (Phase 6)

| Feld | Inhalt |
|---|---|
| Zweck | Auskunft und Datenübertragbarkeit (Art. 15 und 20), Löschung (Art. 17), Datensparsamkeit durch Aufräumen |
| Export | JSON-Datei mit allen eigenen Daten, nur für den angemeldeten Nutzer, ohne Passwort-Hashes und Tokens |
| Löschung | Auf Wunsch des Nutzers, mit Passwort. Konto, Profil, Werke, Sammlungen, Dateien, Favoriten, Folgen, Sitzungen und erhaltene Anfragen werden sofort entfernt. Kommentare auf fremden Seiten bleiben ohne Namen stehen (anonymisiert, kein Personenbezug mehr) |
| Aufräumen | Als gelöscht markierte Werke und Sammlungen nach 30 Tagen endgültig; leere, liegengebliebene Entwürfe nach 30 Tagen |
| Zahlen im Studio | Nur Zahlen zum eigenen Inhalt. Es werden keine Besuche, Aufrufe oder Favoriten gezählt oder ausgewertet |

## 4. Systemmails

| Feld | Inhalt |
|---|---|
| Zweck | E-Mail-Bestätigung, Passwort zurücksetzen, Sicherheitsbenachrichtigungen, Hinweis an den Künstler über eine neue Anfrage (enthält Name, Adresse und Text des Absenders) |
| Rechtsgrundlage | Vertrag (Art. 6 Abs. 1 lit. b) |
| Datenkategorien | E-Mail-Adresse, Künstlername (in der Anrede), einmalige Links |
| Empfänger | E-Mail-Dienst (Auftragsverarbeiter, offen). In der Entwicklung nur Dateien auf dem eigenen Rechner. |
| Speicherdauer | beim Dienstleister nach dessen Vorgabe (AVV prüfen), Links 24 Stunden gültig |

## 5. Zugriffe auf das Endgerät (Cookies, lokaler Speicher)

Siehe [../bauphasen.md](../bauphasen.md), Abschnitt 2.5. Alle aktuellen Einträge sind technisch notwendig oder vom Nutzer gewünscht (kein Einwilligungsbanner nötig). Neu in Phase 3b: `athena-prefs` (Anzeige-Einstellungen), nur im Browser, wird nie an den Server gesendet. Die Suche auf Discover speichert keine Suchbegriffe und wertet nichts personalisiert aus.

## 6. Noch nicht erfasst (kommt mit den Phasen)

- Server-Logs und Backups (Phase 8)
