# Domänenmodell

Entitäten und Beziehungen von ATHENA. Enums stehen als Text im Kommentar der jeweiligen Spalte.

Regeln, die das Diagramm nicht ausdrückt:

- `Comment`: genau eines von `profile_id` / `work_id` ist gesetzt (CHECK). Antworten nur auf Kommentare ohne `parent_id` (maximal 2 Ebenen).
- `ShareLink`: genau eines von `work_id` / `collection_id` (CHECK). Gespeichert wird nur der Hash des Tokens.
- `ExternalLink`: genau eines von `profile_id` / `work_id` (CHECK).
- `CreativeWork.featured_order`: 1 bis 3, je Profil eindeutig.

```mermaid
erDiagram
    User ||--|| ArtistProfile : "besitzt"
    User ||--o{ RefreshToken : "hat"
    ArtistProfile ||--o{ ArtistDiscipline : "übt aus"
    Discipline ||--o{ ArtistDiscipline : "zugeordnet"
    Discipline ||--|{ MediumType : "enthält"
    MediumType ||--o{ MetadataField : "definiert"
    ArtistProfile ||--o{ CreativeWork : "veröffentlicht"
    ArtistProfile ||--o{ Collection : "besitzt"
    ArtistProfile ||--o{ MediaAsset : "lädt hoch"
    ArtistProfile |o--o{ ExternalLink : "verlinkt"
    CreativeWork |o--o{ ExternalLink : "verlinkt"
    MediumType ||--o{ CreativeWork : "typisiert"
    CreativeWork ||--o{ MediaAsset : "enthält"
    MediaAsset ||--o{ MediaVariant : "hat"
    Collection ||--o{ CollectionWork : "ordnet"
    CreativeWork ||--o{ CollectionWork : "gehört zu"
    User |o--o{ Comment : "schreibt"
    ArtistProfile |o--o{ Comment : "Profilkommentar"
    CreativeWork |o--o{ Comment : "Werkkommentar"
    Comment |o--o{ Comment : "Antwort"
    CreativeWork |o--o{ ShareLink : "teilbar über"
    Collection |o--o{ ShareLink : "teilbar über"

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
        uuid family_id "Sitzung"
        string token_hash UK
        datetime session_started_at "begrenzt die Gesamtdauer"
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
        string username UK "immer klein geschrieben"
        string display_name
        string bio "reiner Text, max 2000 Zeichen"
        uuid avatar_asset_id FK
        uuid banner_asset_id FK
        bool comments_enabled
        datetime created_at
        datetime updated_at
    }
    ExternalLink {
        uuid id PK
        uuid profile_id FK
        uuid work_id FK
        string label
        string url "nur https"
        int sort_order
    }
    Discipline {
        uuid id PK
        string slug UK
        string name_key
        int sort_order
        bool is_active
    }
    MediumType {
        uuid id PK
        uuid discipline_id FK
        string slug
        string name_key
        string media_kind "Image, Audio, Video, Text"
        bool is_active
    }
    MetadataField {
        uuid id PK
        uuid medium_type_id FK
        string key
        string label_key
        string data_type "Text, Number, Date, Year, Enum"
        jsonb options
        int sort_order
    }
    ArtistDiscipline {
        uuid profile_id PK
        uuid discipline_id PK
        int sort_order
    }
    CreativeWork {
        uuid id PK
        uuid profile_id FK
        uuid medium_type_id FK
        string title
        string slug
        string description
        string visibility "Draft, Public, Private"
        datetime publish_at
        bool is_featured
        int featured_order "1 bis 3"
        bool comments_enabled
        jsonb metadata
        datetime deleted_at
    }
    MediaAsset {
        uuid id PK
        uuid owner_profile_id FK
        string role "Avatar, Banner (später Werkbilder)"
        string content_type "image/webp"
        datetime created_at
    }
    MediaVariant {
        uuid id PK
        uuid asset_id FK
        string name "s, m, l"
        string storage_key UK
        int width
        int height
        long size_bytes
    }
    Collection {
        uuid id PK
        uuid profile_id FK
        string title
        string slug
        string description
        uuid cover_asset_id
        string visibility "Draft, Public, Private"
        datetime publish_at
        datetime deleted_at
    }
    CollectionWork {
        uuid collection_id PK
        uuid work_id PK
        int position
    }
    Comment {
        uuid id PK
        uuid author_user_id FK
        uuid profile_id FK
        uuid work_id FK
        uuid parent_id FK
        string body
        string status "Visible, Hidden, Deleted"
        datetime seen_by_owner_at
        datetime edited_at
    }
    ShareLink {
        uuid id PK
        uuid work_id FK
        uuid collection_id FK
        string token_hash UK
        datetime expires_at
        datetime revoked_at
    }
```
