# Backend-Module

Die API ist ein modularer Monolith in einem Projekt (`Athena.Api`). Jedes Modul liegt unter `Features/<Name>`. Module greifen nicht aufeinander zu, sondern nur über die Verträge in `Common/Contracts`. Das prüfen die Architektur-Tests (NetArchTest) bei jedem Lauf.

```mermaid
flowchart TB
    subgraph Features["Features (Module)"]
        Identity["Identity<br/>Konto, Anmeldung, Sitzungen, Rollen"]
        Profiles["Profiles<br/>Profil, Links, Bilder-Zuordnung"]
        Disciplines["Disciplines<br/>Kunstrichtungen als Daten"]
        Media["Media<br/>Hochladen, Umwandeln, Ausliefern"]
        Works["Works<br/>Werke, Sammlungen, Serien, Freundes-Links, Highlights"]
        Social["Social<br/>Favoriten, Folgen"]
        Conversations["Conversations<br/>Kommentare, Meldungen, Anfragen"]
        Health["Health<br/>Systemstatus"]
    end

    subgraph Common["Common"]
        Contracts["Contracts<br/>IMediaStorage, IProfileLookup, IPortfolio, IAccountStatus ..."]
        Shared["Gemeinsames<br/>Fehlerformat mit code, Zeit, Sicherheit"]
    end

    Infra["Infrastructure<br/>AthenaDbContext, Migrationen, LocalDisk, Mail"]
    Db[("PostgreSQL")]

    Profiles --> Contracts
    Works --> Contracts
    Social --> Contracts
    Conversations --> Contracts
    Media --> Contracts
    Identity --> Contracts
    Contracts -.->|"umgesetzt von"| Profiles
    Contracts -.->|"umgesetzt von"| Media
    Contracts -.->|"umgesetzt von"| Disciplines
    Contracts -.->|"umgesetzt von"| Works
    Features --> Shared
    Features --> Infra
    Infra --> Db
```

Regeln:

- Ein Modul kennt nur die Schnittstellen aus `Contracts`, nie die Klassen eines anderen Moduls. Beispiel: Works fragt über einen Vertrag, ob ein Medium dem Profil gehört, ohne Media zu kennen.
- Fremdschlüssel zwischen Modulen stehen zentral in `AthenaDbContext`, nicht in den Modul-Konfigurationen.
- Fehler tragen einen stabilen `code`, den das Frontend in Text übersetzt.
- Zeit kommt immer über `TimeProvider`, damit Tests (z. B. `publish_at`) die Uhr steuern können.
