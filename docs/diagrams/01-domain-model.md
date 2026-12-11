# Domain model

Entities and relationships of ATHENA as they are in the database (status Phase 6). Enums are listed as text in the comment of the respective column, `text_array` is a PostgreSQL text list.

Rules the diagram does not express:

- `CreativeWork`: `publish_at` exists only with `visibility = Draft` (CHECK). `featured_order` is 1 to 3 and unique per profile (only when set). `slug` is unique per profile, lowercase and follows the title until `has_been_public` is set. The slug `c` is reserved (collections live under `/@name/c/…`). The discipline is only a reference through `discipline_slug` (disciplines are data, but not a foreign key).
- `media_kind = Audio`: exactly one audio file (`audio_asset_id`), covers are ordinary `WorkImage` rows. An audio work can only become `Public` once the file exists.
- `WorkCollection`: `kind` is `Collection` (free selection) or `Series` (fixed sequence). A work belongs to at most one series (checked on save), but to any number of collections.
- Friend links (`WorkShareLink`, `CollectionShareLink`): only the hash of the token is stored. A work or collection has at most one active link; a new one revokes the old one.
- `Favorite`: `kind` is `Work` or `Collection`, `target_id` points to the respective target (two targets, hence no foreign key; stale entries are ignored when reading). Only the user sees their own favorites and follows, there are no counters.
- Soft delete (`deleted_at`) for works and collections; final removal is done by the cleanup jobs (Phase 6).

```mermaid
erDiagram
    User ||--|| ArtistProfile : "owns"
    User ||--o{ RefreshToken : "has sessions"
    User ||--o{ Favorite : "saves"
    User ||--o{ Follow : "follows"
    ArtistProfile ||--o{ Follow : "is followed"
    ArtistProfile ||--o{ ExternalLink : "links to"
    ArtistProfile ||--o{ ArtistDiscipline : "practices"
    Discipline ||--o{ ArtistDiscipline : "assigned"
    ArtistProfile ||--o{ MediaAsset : "uploads"
    MediaAsset ||--|{ MediaVariant : "has"
    ArtistProfile }o--o| MediaAsset : "avatar and banner"
    ArtistProfile ||--o{ CreativeWork : "publishes"
    Discipline ||..o{ CreativeWork : "discipline_slug"
    CreativeWork ||--o{ WorkImage : "shows"
    MediaAsset ||--o| WorkImage : "image file"
    CreativeWork }o--o| MediaAsset : "audio file"
    CreativeWork ||--o{ WorkShareLink : "shareable via"
    ArtistProfile ||--o{ WorkCollection : "curates"
    WorkCollection ||--o{ CollectionItem : "orders"
    CreativeWork ||--o{ CollectionItem : "belongs to"
    WorkCollection ||--o{ CollectionShareLink : "shareable via"
    Favorite }o..o| CreativeWork : "target work"
    Favorite }o..o| WorkCollection : "target collection"

    User {
        uuid id PK
        string email
        bool email_confirmed
        string security_stamp
        datetime terms_accepted_at
    }
    RefreshToken {
        uuid id PK
        uuid user_id FK
        uuid family_id "session"
        string token_hash UK
        datetime session_started_at "limits the total duration"
        datetime expires_at
        datetime used_at
        datetime revoked_at
        uuid replaced_by_id
        string user_agent
        datetime last_seen_at
    }
    ArtistProfile {
        uuid id PK
        uuid user_id FK
        string username UK "always lowercase"
        string display_name
        string bio "plain text, max 2000 characters"
        uuid avatar_asset_id FK
        uuid banner_asset_id FK
        bool comments_enabled
        datetime created_at
        datetime updated_at
    }
    ExternalLink {
        uuid id PK
        uuid profile_id FK
        string label
        string url "https only"
        int sort_order
    }
    Discipline {
        uuid id PK
        string slug UK
        string name_key
        int sort_order
        bool is_active
    }
    ArtistDiscipline {
        uuid profile_id PK
        uuid discipline_id PK
        int sort_order
    }
    MediaAsset {
        uuid id PK
        uuid owner_profile_id FK
        string role "Avatar, Banner, Work, Audio"
        string content_type "image/webp, audio/mpeg, audio/wav"
        int duration_seconds "audio only"
        datetime created_at
    }
    MediaVariant {
        uuid id PK
        uuid asset_id FK
        string name "s, m, l or audio"
        string storage_key UK
        int width
        int height
        long size_bytes
    }
    CreativeWork {
        uuid id PK
        uuid profile_id FK
        string title
        string slug "unique per profile"
        string description
        string discipline_slug
        int year
        string medium "technique, free text"
        string dimensions "free text"
        string license "all-rights-reserved, cc-by, ..."
        string media_kind "Image, Audio"
        string genre "audio only"
        text_array credits "audio only"
        string transcript "audio only"
        uuid audio_asset_id FK
        text_array tags
        string visibility "Draft, Public, Private"
        datetime publish_at "only for Draft"
        bool has_been_public
        int featured_order "1 to 3, highlight"
        datetime created_at
        datetime updated_at
        datetime deleted_at
    }
    WorkImage {
        uuid id PK
        uuid work_id FK
        uuid asset_id FK
        int position "first image is the cover"
        string alt_text
    }
    WorkShareLink {
        uuid id PK
        uuid work_id FK
        string token_hash UK
        datetime created_at
        datetime expires_at
        datetime revoked_at
    }
    WorkCollection {
        uuid id PK
        uuid profile_id FK
        string kind "Collection, Series"
        string title
        string slug "unique per profile"
        string description
        string visibility "Draft, Public, Private"
        datetime publish_at "only for Draft"
        datetime created_at
        datetime updated_at
        datetime deleted_at
    }
    CollectionItem {
        uuid collection_id PK
        uuid work_id PK
        int position
    }
    CollectionShareLink {
        uuid id PK
        uuid collection_id FK
        string token_hash UK
        datetime created_at
        datetime expires_at
        datetime revoked_at
    }
    Favorite {
        uuid user_id PK
        string kind PK "Work, Collection"
        uuid target_id PK
        datetime created_at
    }
    Follow {
        uuid user_id PK
        uuid profile_id PK
        datetime created_at
    }
```

## Comments, reports and inquiries (Phase 5)

- `Comment`: `profile_id` is always the profile that owns the target; `work_id` is empty for comments on the profile. Replies only to top-level comments (`parent_id` empty, one level). Deleted means `status = Deleted` and an empty body. `author_user_id` becomes empty when the author's account is deleted (the comment stays anonymous). No IP storage. `seen_by_owner_at` empty = new in the inbox.
- `CommentReport`: a user's report of a visible comment, once per user and comment. The admin sets `resolved_at`.
- `Inquiry`: a visitor's inquiry to an artist. If the work is deleted, the inquiry stays (the reference becomes empty).

```mermaid
erDiagram
    User ||--o{ Comment : "writes"
    ArtistProfile ||--o{ Comment : "target profile or work"
    CreativeWork |o--o{ Comment : "target work"
    Comment |o--o{ Comment : "reply"
    Comment ||--o{ CommentReport : "reported"
    User ||--o{ CommentReport : "reports"
    ArtistProfile ||--o{ Inquiry : "receives"
    CreativeWork |o--o{ Inquiry : "refers to"

    Comment {
        uuid id PK
        uuid author_user_id FK "empty after account deletion"
        uuid profile_id FK
        uuid work_id FK
        uuid parent_id FK
        string body "plain text, max 2000"
        string status "Visible, Hidden, Deleted"
        datetime created_at
        datetime edited_at
        datetime seen_by_owner_at
    }
    CommentReport {
        uuid id PK
        uuid comment_id FK
        uuid reporter_user_id FK
        string reason "max 500"
        datetime created_at
        datetime resolved_at
    }
    Inquiry {
        uuid id PK
        uuid profile_id FK
        uuid work_id FK
        string kind "Purchase, Commission, Collaboration, Other"
        string sender_name
        string sender_email
        string message
        datetime created_at
        datetime read_at
    }
```
