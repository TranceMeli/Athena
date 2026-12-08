# Sichtbarkeit von Werken und Sammlungen

Werke, Sammlungen und Serien haben dieselben drei Zustände: Entwurf, Öffentlich, Privat. „Geplant“ ist kein eigener Zustand, sondern ein Entwurf mit `publish_at`. Ob ein Entwurf schon öffentlich ist, wird bei jeder Abfrage ausgewertet (`publish_at <= jetzt`), es gibt keinen Hintergrundjob.

```mermaid
stateDiagram-v2
    [*] --> Draft : Anlegen
    Draft --> Public : Veröffentlichen
    Draft --> Private : Auf privat setzen
    Public --> Private : Verbergen
    Private --> Public : Veröffentlichen
    Public --> Draft : Zurück in den Entwurf
    Private --> Draft : Zurück in den Entwurf
    Draft --> Draft : Datum setzen oder entfernen
    Draft --> [*] : Löschen (weich)
    Public --> [*] : Löschen (weich)
    Private --> [*] : Löschen (weich)

    state Draft {
        [*] --> Ohne_Datum
        Ohne_Datum --> Mit_Datum : publish_at setzen
        Mit_Datum --> Ohne_Datum : publish_at entfernen
        Mit_Datum --> Sichtbar : publish_at erreicht
    }
```

| Zustand | Wer sieht es | Anmerkung |
|---|---|---|
| Entwurf ohne Datum | nur der Besitzer | nicht auffindbar |
| Entwurf mit Datum | nur der Besitzer, ab `publish_at` alle | gilt als öffentlich, sobald das Datum erreicht ist |
| Öffentlich | alle, in Entdecken und Suche | `has_been_public` wird gesetzt; danach ändert sich der Slug nicht mehr |
| Privat | Besitzer; mit Freundes-Link auch Besucher | `noindex`, kein Referrer; Link ist widerrufbar und kann ablaufen |

Weitere Regeln:

- Ein Audio-Werk braucht eine Audiodatei, bevor es öffentlich oder geplant werden kann.
- Eine Sammlung zeigt Besuchern nur ihre öffentlichen Werke. Eine leere Sammlung steht nicht in Listen.
- Der Freundes-Link einer Sammlung zeigt auch die privaten Werke darin (Entwürfe nie). Jedes Werk öffnet sich dann unter `/sc/<token>/<slug>`.
- Gelöschte Werke und Sammlungen sind sofort überall unsichtbar; der Link liefert 404.
