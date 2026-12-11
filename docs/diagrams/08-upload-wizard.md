# Upload wizard

New works are created in the studio under `/studio/works/new` in four steps. The wizard immediately creates a draft "Untitled work"; the step is part of the address (`?work=<id>&step=<n>`), so it survives a reload. Each step saves on its own.

```mermaid
stateDiagram-v2
    [*] --> Files : New work
    Files : 1. Files
    Details : 2. Details
    Visibility : 3. Visibility
    Review : 4. Review
    Done : Done

    Files --> Details : Next (draft and files saved)
    Details --> Files : Back
    Details --> Visibility : Next (title, discipline, year saved)
    Visibility --> Details : Back
    Visibility --> Review : Next (visibility and date saved)
    Review --> Visibility : Back
    Review --> Done : Publish or save
    Done --> [*]

    note right of Files
        Image: up to 10 files, WebP sizes,
        EXIF removed, alt text per image.
        Audio: one MP3 or WAV file,
        tags removed, cover optional.
        The kind cannot be changed afterwards.
    end note
    note right of Review
        Checklist: title, alt text,
        audio file for audio.
        Missing items only block Public.
    end note
```

What happens in the background:

```mermaid
sequenceDiagram
    autonumber
    actor K as Artist
    participant W as Studio (SPA)
    participant A as API
    participant M as Media module
    participant D as PostgreSQL

    K->>W: New work, choose the kind (image or audio)
    W->>A: POST /api/me/works (title Untitled work, visibility draft)
    A->>D: Save the draft (the slug follows the title)
    A-->>W: 201 with the work id
    K->>W: Choose files
    W->>A: Upload a file
    A->>M: Check, convert, strip metadata
    M-->>A: MediaAsset with variants
    A->>D: Link the work image or audio file
    K->>W: Enter details and visibility
    W->>A: PUT /api/me/works/id
    A->>D: The title changes the slug only while has_been_public is false
    K->>W: Publish
    W->>A: PUT /api/me/works/id (visibility public)
    A->>A: Audio without a file is rejected
    A->>D: Set has_been_public, freeze the slug
    A-->>W: 200, link to the public page
```
