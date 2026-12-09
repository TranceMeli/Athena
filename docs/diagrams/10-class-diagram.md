# UML-Klassendiagramme

Stand Phase 6 mit MFA und Sicherheitsprotokoll. Die Diagramme zeigen die fachlichen Klassen (Entitäten) und die Verträge zwischen den Modulen. Spalten und Schlüssel stehen im Domänenmodell ([01-domain-model.md](01-domain-model.md)); hier geht es um Typen, Aufzählungen und Beziehungen. Die Entitäten haben keine Geschäftslogik, sie wird in Endpunkten und Diensten umgesetzt.

Notation: `*--` Komposition (Teil lebt und stirbt mit dem Ganzen), `o--` Aggregation, `-->` gerichtete Assoziation, `..>` Abhängigkeit, `..|>` implementiert.

## Fachklassen

```mermaid
classDiagram
    direction LR

    class User {
        +Guid id
        +string email
        +bool emailConfirmed
        +bool twoFactorEnabled
        +DateTime termsAcceptedAt
    }
    class ArtistProfile {
        +Guid id
        +string username
        +string displayName
        +string bio
        +bool commentsEnabled
    }
    class ExternalLink {
        +string label
        +string url
        +int sortOrder
    }
    class Discipline {
        +string slug
        +string nameKey
        +bool isActive
    }
    class CreativeWork {
        +Guid id
        +string title
        +string slug
        +string disciplineSlug
        +int year
        +string license
        +MediaKind mediaKind
        +Visibility visibility
        +DateTime publishAt
        +bool hasBeenPublic
        +int featuredOrder
        +DateTime deletedAt
    }
    class WorkImage {
        +int position
        +string altText
    }
    class WorkCollection {
        +Guid id
        +CollectionKind kind
        +string title
        +string slug
        +Visibility visibility
        +DateTime deletedAt
    }
    class CollectionItem {
        +int position
    }
    class MediaAsset {
        +Guid id
        +MediaRole role
        +string contentType
        +int durationSeconds
    }
    class MediaVariant {
        +string name
        +string storageKey
        +int width
        +int height
        +long sizeBytes
    }
    class ShareLink {
        <<abstract>>
        +string tokenHash
        +DateTime expiresAt
        +DateTime revokedAt
    }
    class Favorite {
        +FavoriteKind kind
        +Guid targetId
    }
    class Follow {
        +DateTime createdAt
    }
    class Comment {
        +string body
        +CommentStatus status
        +DateTime seenByOwnerAt
    }
    class CommentReport {
        +string reason
        +DateTime resolvedAt
    }
    class Inquiry {
        +InquiryKind kind
        +string senderName
        +string senderEmail
        +string message
        +DateTime readAt
    }
    class RefreshToken {
        +Guid familyId
        +string tokenHash
        +DateTime sessionStartedAt
        +DateTime usedAt
        +DateTime revokedAt
    }
    class AuditEvent {
        +DateTime at
        +Guid actorUserId
        +string name
        +string detail
    }

    class Visibility {
        <<enumeration>>
        Draft
        Public
        Private
    }
    class MediaKind {
        <<enumeration>>
        Image
        Audio
    }
    class CollectionKind {
        <<enumeration>>
        Collection
        Series
    }
    class MediaRole {
        <<enumeration>>
        Avatar
        Banner
        Work
        Audio
    }
    class CommentStatus {
        <<enumeration>>
        Visible
        Hidden
        Deleted
    }
    class InquiryKind {
        <<enumeration>>
        Purchase
        Commission
        Collaboration
        Other
    }
    class FavoriteKind {
        <<enumeration>>
        Work
        Collection
    }

    User "1" --> "1" ArtistProfile : besitzt
    User "1" *-- "0..*" RefreshToken : Sitzungen
    User "1" --> "0..*" Favorite : merkt
    User "1" --> "0..*" Follow : folgt
    ArtistProfile "1" --> "0..*" Follow : wird gefolgt
    ArtistProfile "1" *-- "0..*" ExternalLink
    ArtistProfile "0..*" o-- "0..*" Discipline : übt aus
    ArtistProfile "1" o-- "0..*" MediaAsset : lädt hoch
    MediaAsset "1" *-- "1..*" MediaVariant
    ArtistProfile "1" *-- "0..*" CreativeWork : veröffentlicht
    CreativeWork "1" *-- "0..*" WorkImage
    WorkImage "0..*" --> "1" MediaAsset : Bilddatei
    CreativeWork "0..*" --> "0..1" MediaAsset : Audiodatei
    CreativeWork ..> Discipline : über disciplineSlug
    ArtistProfile "1" *-- "0..*" WorkCollection : kuratiert
    WorkCollection "1" *-- "0..*" CollectionItem
    CollectionItem "0..*" --> "1" CreativeWork
    ShareLink <|-- WorkShareLink
    ShareLink <|-- CollectionShareLink
    CreativeWork "1" *-- "0..1" WorkShareLink : aktiver Link
    WorkCollection "1" *-- "0..1" CollectionShareLink : aktiver Link
    Favorite ..> CreativeWork : Ziel Werk
    Favorite ..> WorkCollection : Ziel Sammlung
    User "0..1" --> "0..*" Comment : schreibt
    ArtistProfile "1" --> "0..*" Comment : Ziel
    CreativeWork "0..1" <-- "0..*" Comment
    Comment "0..1" <-- "0..*" Comment : Antwort
    Comment "1" *-- "0..*" CommentReport
    User "1" --> "0..*" CommentReport : meldet
    ArtistProfile "1" --> "0..*" Inquiry : erhält
    CreativeWork "0..1" <-- "0..*" Inquiry
    CreativeWork --> Visibility
    CreativeWork --> MediaKind
    WorkCollection --> Visibility
    WorkCollection --> CollectionKind
    MediaAsset --> MediaRole
    Comment --> CommentStatus
    Inquiry --> InquiryKind
    Favorite --> FavoriteKind
    User ..> AuditEvent : löst aus (nur Id, kein Fremdschlüssel)
```

Hinweise:

- `AuditEvent` hat keinen Fremdschlüssel auf `User`: Die Konto-Id bleibt nach einer Kontolöschung nur als Zahl stehen. Gespeichert werden weder IP noch E-Mail.
- `ShareLink` ist ein Hilfsbegriff für die beiden Tabellen `WorkShareLink` und `CollectionShareLink`, im Code sind es zwei getrennte Klassen.
- `Favorite` und `Comment.work` sind Verweise, bei denen das Ziel in zwei Tabellen liegen kann beziehungsweise leer wird. Deshalb stehen sie gestrichelt oder mit `0..1`.

## Verträge zwischen den Modulen

Module kennen nur diese Schnittstellen. Die Architektur-Tests (NetArchTest) prüfen das bei jedem Lauf.

```mermaid
classDiagram
    direction TB

    class IProfileLookup {
        <<interface>>
        +FindByUserIdAsync(userId) ProfileSummary
        +FindRefByUserIdAsync(userId) ProfileRef
        +FindRefByUsernameAsync(username) ProfileRef
        +AreCommentsEnabledAsync(profileId) bool
    }
    class IPortfolio {
        <<interface>>
        +FindWorkAsync(profileId, slug) PortfolioWork
        +IsPublicWorkAsync(workId) bool
        +IsPublicCollectionAsync(collectionId) bool
    }
    class IAccountStatus {
        <<interface>>
        +IsActiveAsync(userId) bool
        +GetEmailAsync(userId) string
        +FilterActiveAsync(userIds) Set
    }
    class IProfileImages {
        <<interface>>
        +SaveAsync(profileId, kind, content) ImageSaveResult
        +GetAsync(assetIds) Dictionary
        +DeleteAsync(assetId)
    }
    class IProfileAudio {
        <<interface>>
        +SaveAsync(profileId, content) AudioSaveResult
    }
    class IMediaCleanup {
        <<interface>>
        +DeleteAssetsAsync(assetIds)
        +DeleteAllForProfileAsync(profileId)
        +GetUsageAsync(profileId) MediaUsage
    }
    class IMediaArchive {
        <<interface>>
        +WriteZipAsync(profileId, output)
    }
    class IUserDataSource {
        <<interface>>
        +string Section
        +ExportAsync(userId) object
    }
    class IAuditLog {
        <<interface>>
        +RecordAsync(actorUserId, name, detail)
    }
    class IEmailSender {
        <<interface>>
        +SendAsync(message)
    }
    class IMediaStorage {
        <<interface>>
        +SaveAsync(key, content)
        +OpenReadAsync(key) Stream
        +DeleteAsync(key)
    }

    class ProfileLookup
    class Portfolio
    class AccountStatus
    class ProfileImages
    class ProfileAudio
    class MediaCleanup
    class MediaArchive
    class AuditLog
    class DevFileEmailSender
    class LocalDiskMediaStorage
    class ProfileDataSource
    class WorkDataSource
    class SocialDataSource
    class ConversationsDataSource

    IProfileLookup <|.. ProfileLookup : Profiles
    IPortfolio <|.. Portfolio : Works
    IAccountStatus <|.. AccountStatus : Identity
    IProfileImages <|.. ProfileImages : Media
    IProfileAudio <|.. ProfileAudio : Media
    IMediaCleanup <|.. MediaCleanup : Media
    IMediaArchive <|.. MediaArchive : Media
    IAuditLog <|.. AuditLog : Identity
    IEmailSender <|.. DevFileEmailSender : Infrastructure
    IMediaStorage <|.. LocalDiskMediaStorage : Media
    IUserDataSource <|.. ProfileDataSource : Profiles
    IUserDataSource <|.. WorkDataSource : Works
    IUserDataSource <|.. SocialDataSource : Social
    IUserDataSource <|.. ConversationsDataSource : Conversations

    ProfileImages ..> IMediaStorage
    ProfileAudio ..> IMediaStorage
    MediaArchive ..> IMediaStorage
    MediaCleanup ..> IMediaStorage
    WorkDataSource ..> IProfileLookup
    ConversationsDataSource ..> IProfileLookup
    SocialDataSource ..> IProfileLookup
```

Ablauf der Datenexporte und Löschungen über diese Verträge: [09-account-deletion.md](09-account-deletion.md).
