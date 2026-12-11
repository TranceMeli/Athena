# Backend modules

The API is a modular monolith in one project (`Athena.Api`). Each module lives under `Features/<Name>`. Modules do not access each other directly, only through the contracts in `Common/Contracts`. The architecture tests (NetArchTest) check this on every run.

```mermaid
flowchart TB
    subgraph Features["Features (modules)"]
        Identity["Identity<br/>Account, sign-in, sessions, roles, MFA, security log"]
        Profiles["Profiles<br/>Profile, links, image assignment"]
        Disciplines["Disciplines<br/>Art disciplines as data"]
        Media["Media<br/>Upload, convert, serve"]
        Works["Works<br/>Works, collections, series, friend links, highlights"]
        Social["Social<br/>Favorites, follows"]
        Conversations["Conversations<br/>Comments, reports, inquiries"]
        Health["Health<br/>System status"]
    end

    subgraph Common["Common"]
        Contracts["Contracts<br/>IMediaStorage, IProfileLookup, IPortfolio, IAccountStatus ..."]
        Shared["Shared<br/>Error format with code, time, security"]
    end

    Infra["Infrastructure<br/>AthenaDbContext, migrations, LocalDisk, mail"]
    Db[("PostgreSQL")]

    Profiles --> Contracts
    Works --> Contracts
    Social --> Contracts
    Conversations --> Contracts
    Media --> Contracts
    Identity --> Contracts
    Contracts -.->|"implemented by"| Profiles
    Contracts -.->|"implemented by"| Media
    Contracts -.->|"implemented by"| Disciplines
    Contracts -.->|"implemented by"| Works
    Features --> Shared
    Features --> Infra
    Infra --> Db
```

Rules:

- A module knows only the interfaces from `Contracts`, never the classes of another module. Example: Works asks through a contract whether a medium belongs to the profile, without knowing Media.
- Foreign keys between modules are defined centrally in `AthenaDbContext`, not in the module configurations.
- Errors carry a stable `code` that the frontend translates into text.
- Time always comes through `TimeProvider`, so tests (for example `publish_at`) can control the clock.
