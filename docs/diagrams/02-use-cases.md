# Anwendungsfälle

Mermaid kennt kein UML-Anwendungsfalldiagramm, daher als Flussdiagramm: Akteure links, Anwendungsfälle in Bereichen rechts. Alle gezeigten Anwendungsfälle sind gebaut (Stand Phase 6); erweiterte Filter und kuratierte Sammlungen in Entdecken folgen mit Phase 7.
Rechte werden vererbt: Angemeldete Nutzer können alles, was Besucher können. Künstler können alles, was angemeldete Nutzer können. Jeder Nutzer ist zugleich Künstler mit eigenem Profil.

```mermaid
flowchart LR
    Guest(["Besucher (anonym)"])
    User(["Angemeldeter Nutzer"])
    Artist(["Künstler (Besitzer)"])
    Admin(["Admin"])
    Friend(["Freund mit Link"])

    User -. "erweitert" .-> Guest
    Artist -. "erweitert" .-> User

    subgraph Public["Öffentlicher Bereich"]
        UC1("Profile, Werke, Sammlungen und Serien ansehen")
        UC2("Entdecken: Suche, Disziplin, Jahr, Sortierung")
        UC3("Registrieren, E-Mail bestätigen, Anmelden")
        UC5("Bilder zoomen, Audio anhören")
        UC6("Anzeige-Einstellungen: Modus, Bewegung, Textgröße, Kontrast")
        UC4("Kommentieren und antworten")
        UC7("Anfrage an Künstler senden")
        UC8("Teilen (Einbetten später)")
    end

    subgraph Account["Konto"]
        UC30("Werke und Sammlungen als Favorit merken")
        UC31("Künstlern folgen, Neues sehen")
        UC17("Passwort, E-Mail und Sitzungen verwalten")
        UC32("Konto löschen, Daten exportieren")
    end

    subgraph Studio["Studio (geschützt)"]
        UC10("Profil, Bilder und Disziplinen verwalten")
        UC11("Werk im Assistenten anlegen, bearbeiten, löschen")
        UC12("Bilder und Audio hochladen, Metadaten entfernen")
        UC13("Sichtbarkeit und Veröffentlichungsdatum setzen")
        UC14("Freundes-Link für Werk oder Sammlung erzeugen und widerrufen")
        UC15("Sammlungen und Serien verwalten, Reihenfolge festlegen")
        UC18("Highlights auf dem Profil wählen")
        UC16("Kommentare und Anfragen im Posteingang, ausblenden, löschen")
        UC19("Zahlen zum eigenen Inhalt ansehen")
    end

    subgraph Admin_["Verwaltung"]
        UC20("Disziplinen pflegen")
        UC21("Gemeldete Kommentare entscheiden")
    end

    Guest --> UC1
    Guest --> UC2
    Guest --> UC3
    Guest --> UC5
    Guest --> UC6
    User --> UC4
    User --> UC7
    User --> UC8
    User --> UC30
    User --> UC31
    User --> UC17
    User --> UC32
    Friend -- "nur ansehen, kein Kommentar" --> UC1
    Artist --> UC10
    Artist --> UC11
    Artist --> UC15
    Artist --> UC18
    Artist --> UC16
    Artist --> UC19
    Admin --> UC20
    Admin --> UC21

    UC11 -. "include" .-> UC12
    UC11 -. "include" .-> UC13
    UC14 -. "extend, wenn Privat" .-> UC13
    UC4 -. "include, Konto nötig" .-> UC3
    UC30 -. "include, Konto nötig" .-> UC3

```

| Bereich | Stand |
|---|---|
| Registrierung, Anmeldung, Konto, Sitzungen | gebaut (Phase 1) |
| Profil, Disziplinen, Bilder, öffentliche Profilseite | gebaut (Phase 2) |
| Werke, Sichtbarkeit, Freundes-Link, Entdecken, Zoom, Audio, Upload-Assistent, Einstellungen | gebaut (Phase 3) |
| Sammlungen, Serien, Highlights, Favoriten, Folgen | gebaut (Phase 4) |
| Kommentare mit Moderation und Meldungen, Anfragen, Teilen | gebaut (Phase 5), Einbetten bewusst später |
| Übersicht mit Zahlen (ohne Tracking), Konto löschen, Datenexport, Aufräumjob | gebaut (Phase 6) |
| Erweiterte Filter | geplant (Phase 7) |
