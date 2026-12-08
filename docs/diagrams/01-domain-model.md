# Domänenmodell

Entitäten und Beziehungen von ATHENA, so wie sie in der Datenbank stehen (Stand Phase 6). Enums stehen als Text im Kommentar der jeweiligen Spalte, `text_array` ist eine PostgreSQL-Textliste.

Regeln, die das Diagramm nicht ausdrückt:

- `CreativeWork`: `publish_at` gibt es nur bei `visibility = Draft` (CHECK). `featured_order` ist 1 bis 3 und je Profil eindeutig (nur wenn gesetzt). `slug` ist je Profil eindeutig, klein geschrieben und folgt dem Titel, bis `has_been_public` gesetzt ist. Der Slug `c` ist reserviert (Sammlungen liegen unter `/@name/c/…`). Die Disziplin ist nur ein Verweis über `discipline_slug` (Disziplinen sind Daten, aber kein Fremdschlüssel).
- `media_kind = Audio`: genau eine Audiodatei (`audio_asset_id`), Cover sind normale `WorkImage`. Ein Audio-Werk kann erst `Public` werden, wenn die Datei da ist.
- `WorkCollection`: `kind` ist `Collection` (freie Auswahl) oder `Series` (feste Reihe). Ein Werk gehört höchstens zu einer Serie (wird beim Speichern geprüft), aber zu beliebig vielen Sammlungen.
- Freundes-Links (`WorkShareLink`, `CollectionShareLink`): gespeichert wird nur der Hash des Tokens. Ein Werk oder eine Sammlung hat höchstens einen aktiven Link, ein neuer widerruft den alten.
- `Favorite`: `kind` ist `Work` oder `Collection`, `target_id` verweist auf das jeweilige Ziel (zwei Ziele, daher kein Fremdschlüssel; veraltete Einträge werden beim Lesen ignoriert). Favoriten und Folgen sieht nur der Nutzer selbst, es gibt keine Zähler.
- Soft Delete (`deleted_at`) bei Werken und Sammlungen; endgültiges Entfernen kommt mit den Aufräumjobs (Phase 6).

```mermaid
erDiagram
    User ||--|| ArtistProfile : "besitzt"
    User ||--o{ RefreshToken : "hat Sitzungen"
    User ||--o{ Favorite : "merkt"
    User ||--o{ Follow : "folgt"
    ArtistProfile ||--o{ Follow : "wird gefolgt"
    ArtistProfile ||--o{ ExternalLink : "verlinkt"
    ArtistProfile ||--o{ ArtistDiscipline : "übt aus"
    Discipline ||--o{ ArtistDiscipline : "zugeordnet"
    ArtistProfile ||--o{ MediaAsset : "lädt hoch"
    MediaAsset ||--|{ MediaVariant : "hat"
    ArtistProfile }o--o| MediaAsset : "Avatar und Banner"
    ArtistProfile ||--o{ CreativeWork : "veröffentlicht"
    Discipline ||..o{ CreativeWork : "discipline_slug"
    CreativeWork ||--o{ WorkImage : "zeigt"
    MediaAsset ||--o| WorkImage : "Bilddatei"
    CreativeWork }o--o| MediaAsset : "Audiodatei"
    CreativeWork ||--o{ WorkShareLink : "teilbar über"
    ArtistProfile ||--o{ WorkCollection : "kuratiert"
    WorkCollection ||--o{ CollectionItem : "ordnet"
    CreativeWork ||--o{ CollectionItem : "gehört zu"
    WorkCollection ||--o{ CollectionShareLink : "teilbar über"
    Favorite }o..o| CreativeWork : "Ziel Werk"
    Favorite }o..o| WorkCollection : "Ziel Sammlung"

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
        int duration_seconds "nur Audio"
        datetime created_at
    }
    MediaVariant {
        uuid id PK
        uuid asset_id FK
        string name "s, m, l oder audio"
        string storage_key UK
        int width
        int height
        long size_bytes
    }
    CreativeWork {
        uuid id PK
        uuid profile_id FK
        string title
        string slug "je Profil eindeutig"
        string description
        string discipline_slug
        int year
        string medium "Technik, Freitext"
        string dimensions "Freitext"
        string license "all-rights-reserved, cc-by, ..."
        string media_kind "Image, Audio"
        string genre "nur Audio"
        text_array credits "nur Audio"
        string transcript "nur Audio"
        uuid audio_asset_id FK
        text_array tags
        string visibility "Draft, Public, Private"
        datetime publish_at "nur bei Draft"
        bool has_been_public
        int featured_order "1 bis 3, Highlight"
        datetime created_at
        datetime updated_at
        datetime deleted_at
    }
    WorkImage {
        uuid id PK
        uuid work_id FK
        uuid asset_id FK
        int position "erstes Bild ist das Titelbild"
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
        string slug "je Profil eindeutig"
        string description
        string visibility "Draft, Public, Private"
        datetime publish_at "nur bei Draft"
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

## Kommentare, Meldungen und Anfragen (Phase 5)

- `Comment`: `profile_id` ist immer das Profil, dem das Ziel gehört; `work_id` ist leer bei Kommentaren auf dem Profil. Antworten nur auf Hauptkommentare (`parent_id` leer, eine Ebene). Gelöscht heißt `status = Deleted` und leerer Text. `author_user_id` wird leer, wenn das Konto des Autors gelöscht wird (Kommentar bleibt anonym). Keine IP-Speicherung. `seen_by_owner_at` leer = neu im Posteingang.
- `CommentReport`: Meldung eines sichtbaren Kommentars durch einen Nutzer, je Nutzer und Kommentar einmal. `resolved_at` setzt der Admin.
- `Inquiry`: Anfrage eines Besuchers an einen Künstler. Wird das Werk gelöscht, bleibt die Anfrage (Verweis wird leer).

```mermaid
erDiagram
    User ||--o{ Comment : "schreibt"
    ArtistProfile ||--o{ Comment : "Ziel Profil oder Werk"
    CreativeWork |o--o{ Comment : "Ziel Werk"
    Comment |o--o{ Comment : "Antwort"
    Comment ||--o{ CommentReport : "gemeldet"
    User ||--o{ CommentReport : "meldet"
    ArtistProfile ||--o{ Inquiry : "erhält"
    CreativeWork |o--o{ Inquiry : "bezieht sich auf"

    Comment {
        uuid id PK
        uuid author_user_id FK "leer nach Kontolöschung"
        uuid profile_id FK
        uuid work_id FK
        uuid parent_id FK
        string body "reiner Text, max 2000"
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
