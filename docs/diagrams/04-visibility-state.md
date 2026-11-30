# Lebenszyklus und Sichtbarkeit eines Werks

Geplant ist kein eigener Zustand: `visibility = Public` mit `publish_at` in der Zukunft. Sichtbar ist ein Werk, wenn es Public ist und `publish_at` leer oder erreicht ist (Abfrage prüft `publish_at <= jetzt`, kein Hintergrundjob).
Ein Freundes-Link erlaubt nur Ansehen, nie Kommentieren.

```mermaid
stateDiagram-v2
    direction LR

    [*] --> Draft : Werk angelegt

    Draft : Entwurf
    Draft : nur Besitzer und Admin

    state "Public, geplant" as Scheduled
    Scheduled : publish_at liegt in der Zukunft
    Scheduled : noch nicht sichtbar

    state "Public, live" as Live
    Live : für alle sichtbar und auffindbar
    Live : Kommentare nur mit Konto und comments_enabled

    state "Privat: nur Besitzer, optional mit Freundes-Link" as Private {
        direction LR
        [*] --> LinkInactive
        LinkInactive : Link inaktiv
        LinkActive : Link aktiv (Token, noindex)
        LinkInactive --> LinkActive : Link erzeugen
        LinkActive --> LinkInactive : widerrufen oder abgelaufen
    }

    Deleted : Soft Delete (deleted_at)

    Draft --> Live : veröffentlichen ohne Datum
    Draft --> Scheduled : veröffentlichen mit Datum
    Scheduled --> Live : publish_at erreicht
    Scheduled --> Draft : Planung zurückziehen
    Live --> Private : zurückziehen
    Private --> Live : wieder veröffentlichen
    Live --> Draft : in Entwurf zurücksetzen
    Private --> Draft : in Entwurf zurücksetzen
    Draft --> Deleted : löschen
    Live --> Deleted : löschen
    Private --> Deleted : löschen
    Deleted --> [*]
```
