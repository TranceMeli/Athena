# UML class diagrams

Status Phase 6 with MFA and the security log. The diagrams show the domain classes (entities) and the contracts between the modules. Columns and keys are in the domain model ([01-domain-model.md](01-domain-model.md)); this page is about types, enumerations and relationships. The entities have no business logic; it lives in endpoints and services.

Notation: `*--` composition (the part lives and dies with the whole), `o--` aggregation, `-->` directed association, `..>` dependency, `..|>` implements.

## Domain classes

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

    User "1" --> "1" ArtistProfile : owns
    User "1" *-- "0..*" RefreshToken : sessions
    User "1" --> "0..*" Favorite : saves
    User "1" --> "0..*" Follow : follows
    ArtistProfile "1" --> "0..*" Follow : is followed
    ArtistProfile "1" *-- "0..*" ExternalLink
    ArtistProfile "0..*" o-- "0..*" Discipline : practices
    ArtistProfile "1" o-- "0..*" MediaAsset : uploads
    MediaAsset "1" *-- "1..*" MediaVariant
    ArtistProfile "1" *-- "0..*" CreativeWork : publishes
    CreativeWork "1" *-- "0..*" WorkImage
    WorkImage "0..*" --> "1" MediaAsset : image file
    CreativeWork "0..*" --> "0..1" MediaAsset : audio file
    CreativeWork ..> Discipline : via disciplineSlug
    ArtistProfile "1" *-- "0..*" WorkCollection : curates
    WorkCollection "1" *-- "0..*" CollectionItem
    CollectionItem "0..*" --> "1" CreativeWork
    ShareLink <|-- WorkShareLink
    ShareLink <|-- CollectionShareLink
    CreativeWork "1" *-- "0..1" WorkShareLink : active link
    WorkCollection "1" *-- "0..1" CollectionShareLink : active link
    Favorite ..> CreativeWork : target work
    Favorite ..> WorkCollection : target collection
    User "0..1" --> "0..*" Comment : writes
    ArtistProfile "1" --> "0..*" Comment : target
    CreativeWork "0..1" <-- "0..*" Comment
    Comment "0..1" <-- "0..*" Comment : reply
    Comment "1" *-- "0..*" CommentReport
    User "1" --> "0..*" CommentReport : reports
    ArtistProfile "1" --> "0..*" Inquiry : receives
    CreativeWork "0..1" <-- "0..*" Inquiry
    CreativeWork --> Visibility
    CreativeWork --> MediaKind
    WorkCollection --> Visibility
    WorkCollection --> CollectionKind
    MediaAsset --> MediaRole
    Comment --> CommentStatus
    Inquiry --> InquiryKind
    Favorite --> FavoriteKind
    User ..> AuditEvent : triggers (id only, no foreign key)
```

Notes:

- `AuditEvent` has no foreign key to `User`: after an account is deleted, the account id stays only as a plain number. Neither IP nor email is stored.
- `ShareLink` is a helper term for the two tables `WorkShareLink` and `CollectionShareLink`; in the code they are two separate classes.
- `Favorite` and `Comment.work` are references whose target can be in one of two tables or become empty. That is why they are dashed or marked `0..1`.

## Contracts between the modules

Modules know only these interfaces. The architecture tests (NetArchTest) check this on every run.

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

Flow of the data exports and deletions through these contracts: [09-account-deletion.md](09-account-deletion.md).
