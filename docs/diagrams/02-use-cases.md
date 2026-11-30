# Anwendungsfälle

Mermaid kennt kein UML-Anwendungsfalldiagramm, daher als Flussdiagramm: Akteure links, Anwendungsfälle in Bereichen rechts.
Rechte werden vererbt: Angemeldete Nutzer können alles, was Besucher können. Künstler können alles, was angemeldete Nutzer können.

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
        UC1("Profile, Werke und Sammlungen ansehen")
        UC2("Entdecken: Suche und Disziplinfilter")
        UC3("Registrieren und Anmelden")
        UC4("Kommentieren und antworten")
    end

    subgraph Studio["Studio (geschützt)"]
        UC10("Profil und Disziplinen verwalten")
        UC11("Werk anlegen, bearbeiten, löschen")
        UC12("Medien hochladen")
        UC13("Sichtbarkeit und Veröffentlichungsdatum setzen")
        UC14("Freundes-Link erzeugen und widerrufen")
        UC15("Sammlung verwalten und Reihenfolge festlegen")
        UC16("Kommentare moderieren")
        UC17("Konto und Sitzungen verwalten")
    end

    subgraph Admin_["Verwaltung"]
        UC20("Disziplinen und Medientypen pflegen")
        UC21("Gemeldete Inhalte moderieren")
    end

    Guest --> UC1
    Guest --> UC2
    Guest --> UC3
    User --> UC4
    Friend -- "nur ansehen, kein Kommentar" --> UC1
    Artist --> UC10
    Artist --> UC11
    Artist --> UC15
    Artist --> UC16
    Artist --> UC17
    Admin --> UC20
    Admin --> UC21

    UC11 -. "include" .-> UC12
    UC11 -. "include" .-> UC13
    UC14 -. "extend, wenn Privat" .-> UC13
    UC4 -. "include, Konto nötig" .-> UC3
```
