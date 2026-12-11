# Use cases

Mermaid has no UML use case diagram, so this is a flowchart: actors on the left, use cases grouped by area on the right. All use cases shown are built (status Phase 6); extended filters and curated collections in Discover follow with Phase 7.
Rights are inherited: signed-in users can do everything visitors can. Artists can do everything signed-in users can. Every user is also an artist with their own profile.

```mermaid
flowchart LR
    Guest(["Visitor (anonymous)"])
    User(["Signed-in user"])
    Artist(["Artist (owner)"])
    Admin(["Admin"])
    Friend(["Friend with link"])

    User -. "extends" .-> Guest
    Artist -. "extends" .-> User

    subgraph Public["Public area"]
        UC1("View profiles, works, collections and series")
        UC2("Discover: search, discipline, year, sorting")
        UC3("Register, confirm email, sign in")
        UC5("Zoom images, listen to audio")
        UC6("Display preferences: mode, motion, text size, contrast")
        UC4("Comment and reply")
        UC7("Send an inquiry to an artist")
        UC8("Share (embedding later)")
    end

    subgraph Account["Account"]
        UC30("Save works and collections as favorites")
        UC31("Follow artists, see what is new")
        UC17("Manage password, email and sessions")
        UC32("Delete account, export data")
    end

    subgraph Studio["Studio (protected)"]
        UC10("Manage profile, images and disciplines")
        UC11("Create, edit and delete a work in the wizard")
        UC12("Upload images and audio, strip metadata")
        UC13("Set visibility and publish date")
        UC14("Create and revoke a friend link for a work or collection")
        UC15("Manage collections and series, set the order")
        UC18("Choose highlights on the profile")
        UC16("Comments and inquiries in the inbox, hide, delete")
        UC19("View numbers about your own content")
    end

    subgraph Admin_["Administration"]
        UC20("Maintain disciplines")
        UC21("Decide on reported comments")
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
    Friend -- "view only, no comments" --> UC1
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
    UC14 -. "extend, if private" .-> UC13
    UC4 -. "include, account needed" .-> UC3
    UC30 -. "include, account needed" .-> UC3

```

| Area | Status |
|---|---|
| Registration, sign-in, account, sessions | built (Phase 1) |
| Profile, disciplines, images, public profile page | built (Phase 2) |
| Works, visibility, friend link, Discover, zoom, audio, upload wizard, preferences | built (Phase 3) |
| Collections, series, highlights, favorites, follows | built (Phase 4) |
| Comments with moderation and reports, inquiries, sharing | built (Phase 5), embedding deliberately later |
| Overview with numbers (no tracking), account deletion, data export, cleanup job | built (Phase 6) |
| Extended filters | planned (Phase 7) |
