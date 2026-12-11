# Visibility of works and collections

Works, collections and series have the same three states: Draft, Public, Private. "Scheduled" is not a state of its own but a draft with `publish_at`. Whether a draft is already public is evaluated on every query (`publish_at <= now`); there is no background job.

```mermaid
stateDiagram-v2
    [*] --> Draft : Create
    Draft --> Public : Publish
    Draft --> Private : Set to private
    Public --> Private : Hide
    Private --> Public : Publish
    Public --> Draft : Back to draft
    Private --> Draft : Back to draft
    Draft --> Draft : Set or remove date
    Draft --> [*] : Delete (soft)
    Public --> [*] : Delete (soft)
    Private --> [*] : Delete (soft)

    state Draft {
        [*] --> Without_date
        Without_date --> With_date : set publish_at
        With_date --> Without_date : remove publish_at
        With_date --> Visible : publish_at reached
    }
```

| State | Who sees it | Note |
|---|---|---|
| Draft without a date | only the owner | not discoverable |
| Draft with a date | only the owner, everyone from `publish_at` on | counts as public as soon as the date is reached |
| Public | everyone, in Discover and search | `has_been_public` is set; after that the slug no longer changes |
| Private | the owner; visitors with a friend link | `noindex`, no referrer; the link can be revoked and can expire |

Further rules:

- An audio work needs an audio file before it can become public or scheduled.
- A collection shows visitors only its public works. An empty collection does not appear in lists.
- The friend link of a collection also shows the private works in it (never drafts). Each work then opens under `/sc/<token>/<slug>`.
- Deleted works and collections are invisible everywhere immediately; the link returns 404.
