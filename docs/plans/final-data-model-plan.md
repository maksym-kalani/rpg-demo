# Final Data Model — Backlog Coverage Plan

## Scope

This document models the database schema needed to cover every **Backlog** story
in `docs/user-stories.md` that doesn't yet have a plan, plus small extensions
to entities already planned elsewhere (`GameSystem`, `StoredFile`) or already
live (`AppUser`). It is **schema only** — no services, endpoints, or DTOs.
Each feature area should get its own thin implementation plan (mirroring
`docs/plans/ban-feature-plan.md`) that references the tables defined here.

Repo conventions followed throughout (see existing entities/configs for
precedent): `Guid` PK unless it's a pure join table (then composite PK,
matching `AppUserRole`); one `IEntityTypeConfiguration<T>` file per entity;
enums stored as strings via `.HasConversion<string>()` (matches
`RevokeReason`, `FileCategory`); soft-state-via-nullable-timestamp instead of
boolean flags where the repo already does this (`UnbannedAt`, `DeletedAt`).

## Decisions confirmed with the user

- **Campaigns and oneshots share one table**, `GameSession`. A `Campaign` is a
  lightweight parent (title, GM, game system, recurrence). A oneshot is a
  `GameSession` with `CampaignId = null`. Every feature that attaches to "a
  scheduled game" (applications, invites, comments, photos, participants)
  has exactly one FK target instead of two.
- **Recurring sessions are pre-generated rows**, not computed on the fly. A
  `Campaign` stores a simple weekly recurrence hint; an app-level action
  materializes real `GameSession` rows N weeks ahead. Every session is always
  a real row you can cancel/comment/attach photos to independently.
- **Comments use dedicated tables per target** (`SessionComment` for
  sessions; game-system comments were later merged into `GameSystemReview`,
  see below), not one polymorphic table — matches the repo's existing
  preference for real FK constraints over `TargetType`/`TargetId` pairs.
  Applications and invites follow the same reasoning for consistency, since
  they have the same two-target shape.
- **Notifications are one dual-purpose table.** `Notification` holds both the
  in-app inbox fields (`IsRead`) and the push-delivery outbox fields
  (`PushStatus`, `PushSentAt`). A worker polls `WHERE PushStatus = 'Pending'`
  and sends via Firebase; a `GET /api/notifications/push-history?days=N`-style
  endpoint reads `WHERE PushStatus = 'Sent' AND PushSentAt >= now - N days`.
  Users can register **multiple devices** (`DeviceToken`, many rows per user).
- **A game-system rating and a game-system comment are the same row.**
  `GameSystemReview` replaces the earlier separate `GameSystemRating` +
  `GameSystemComment` tables — one row per user per system, a required score
  plus an optional text body. Session comments stay a separate,
  unlimited-per-user thread (`SessionComment`) — that story was never merged.
- **`UserAvailability` was cut.** The "see free slots in my calendar" story
  is fully answered by computing gaps in the user's own `GameSession`
  commitments (via `SessionParticipant`) — no separate declared-availability
  table is needed for it. See [Deliberately not modeled](#deliberately-not-modeled).
- **Campaign and Event get cover images** through the same `StoredFile`
  mechanism already planned for `GameSystem`/`AppUser` (file-uploads-plan.md),
  extended with nullable `CampaignId`/`EventId` FKs and two new single-slot
  categories, rather than a bespoke `ImageUrl` column on each.
- **Public profile gets a `Bio` column on `AppUser`** and a new
  `UserSocialLink` table (many rows per user) for external links — nickname
  is already `UserName` (`username-primary-identifier-plan.md`), avatar is
  the already-planned `StoredFile` `ProfilePicture` category.

## Story → table mapping

| Backlog story | New table(s) |
|---|---|
| Rate and review a game system (one combined rating + comment per user) | `GameSystemReview` |
| GM creates a campaign | `Campaign` |
| Create a oneshot session | `GameSession` (`CampaignId = null`) |
| GM schedules recurring sessions | `Campaign` recurrence columns + generated `GameSession` rows |
| Apply to join a campaign or oneshot | `CampaignApplication`, `SessionApplication` |
| GM reviews/resolves applications | same tables, `Status`/`ReviewedBy*` columns |
| GM invites a specific player | `CampaignInvite`, `SessionInvite` |
| In-app notifications | `Notification` |
| Push notifications (Firebase) | `Notification` (`PushStatus`/`PushSentAt`), `DeviceToken` |
| See free slots in my calendar | computed query, no new table (see [Deliberately not modeled](#deliberately-not-modeled)) |
| Favorite games on profile | `UserFavoriteGameSystem` |
| Send/accept/decline friend requests, friends list | `FriendRequest` |
| Comment on a session | `SessionComment` |
| Public profile: bio + links to other socials | `AppUser.Bio` + `UserSocialLink` |
| Session stats on profile | computed query, no new table (see below) |
| Mark a session cancelled | `GameSession.Status` / `CancelledAt` / `CancelledByUserId` |
| Create/attend an event | `Event`, `EventAttendee` |
| Activity feed (friend sessions/games/campaigns) | computed query, no new table (see below) |
| Attach photos to a session | extends the *planned* `StoredFile` with a `GameSessionId` FK + `SessionPhoto` category |
| Cover image for a campaign / event | extends the *planned* `StoredFile` with `CampaignId`/`EventId` FKs + `CampaignCover`/`EventCover` categories |
| Profile picture for a user | already covered — the *planned* `StoredFile` `ProfilePicture` category (`OwnerUserId`); no change needed here |
| Icon/background image for a game system | already covered — the *planned* `StoredFile` `GameSystemIcon`/`GameSystemBackground` categories; no change needed here |

## Entity-relationship diagram

Full structure — live tables, planned-but-unbuilt tables (`StoredFile`, and
`GameSystem`'s soft-delete columns), and every new table from this doc.
Diagram sources live in `docs/diagrams/` (not inlined here) and list **every
column** of every table, not just PK/FK — the trimmed-to-FK version from an
earlier draft has been superseded. Solid lines = required (non-null) FK;
dashed lines = optional (nullable) FK.

- PlantUML: [`docs/diagrams/final-data-model.puml`](../diagrams/final-data-model.puml) → rendered [`docs/diagrams/final-data-model-plantuml.svg`](../diagrams/final-data-model-plantuml.svg)
- Mermaid: [`docs/diagrams/final-data-model.mmd`](../diagrams/final-data-model.mmd) → rendered [`docs/diagrams/final-data-model-mermaid.png`](../diagrams/final-data-model-mermaid.png) (white background)

![Final data model — PlantUML](../diagrams/final-data-model-plantuml.svg)

![Final data model — Mermaid](../diagrams/final-data-model-mermaid.png)

## New enums

`src/Unrolld.Data/Entities/` — one file per enum, string-converted in config:

```csharp
public enum GameSessionStatus { Scheduled, Cancelled, Completed }
public enum SessionParticipantStatus { Confirmed, Declined, Attended, NoShow }
public enum ApplicationStatus { Pending, Accepted, Rejected, Withdrawn }
public enum InviteStatus { Pending, Accepted, Declined, Cancelled }
public enum FriendRequestStatus { Pending, Accepted, Declined }
public enum EventType { Meetup, Festival, Kickstarter }
public enum EventAttendanceStatus { Interested, Going }
public enum NotificationType
{
    FriendRequestReceived, FriendRequestAccepted,
    ApplicationReceived, ApplicationAccepted, ApplicationRejected,
    InviteReceived,
    SessionScheduled, SessionCancelled, SessionReminder,
    CommentAdded
}
public enum PushDeliveryStatus { Pending, Sent, Failed, Skipped }
public enum DevicePlatform { Ios, Android, Web }
```

`ApplicationStatus` and `InviteStatus` are shared by both the campaign and
oneshot variants of each table — same meaning, same enum, two tables because
the FK target differs.

## Modified existing entities

### `AppUser` — new `Bio` column

New nullable column **`Bio`** (`string?`, `[MaxLength(1000)]`) for the public
profile story. Nickname/username is already handled by
`username-primary-identifier-plan.md`; external links live in the new
`UserSocialLink` table below (many per user, not a single column); avatar is
the already-planned `StoredFile` `ProfilePicture` category.

### `GameSystem` — one new column, alongside soft-delete-plan.md's additions

`soft-delete-plan.md` already plans `DeletedAt`/`DeletedByUserId`. Add one
more column in the same migration: **`CreatedByUserId` (`string?`, FK →
`AppUser`, `SetNull`)**. Nothing currently tracks who added a game system,
and the activity-feed story ("added games") and profile-stats story both
need it. Whoever implements `soft-delete-plan.md` should fold this column
into that same `AddGameSystemSoftDelete`-equivalent migration rather than a
separate one.

### `StoredFile` (planned, not yet built — file-uploads-plan.md)

Three additions, all landing after their respective parent tables exist (see
[migration sequencing](#migration-sequencing)):

- `FileCategory` gains `SessionPhoto`, `CampaignCover`, `EventCover`.
- New nullable column `GameSessionId` (`Guid?`, FK → `GameSession`, cascade),
  nav `GameSession?`. Cardinality: many per session (like `GameFile`), no
  uniqueness constraint.
- New nullable column `CampaignId` (`Guid?`, FK → `Campaign`, cascade), nav
  `Campaign?`. Single slot: partial unique index `(CampaignId, Category)`
  filtered `WHERE "Category" = 'CampaignCover'`.
- New nullable column `EventId` (`Guid?`, FK → `Event`, cascade), nav
  `Event?`. Single slot: partial unique index `(EventId, Category)` filtered
  `WHERE "Category" = 'EventCover'`.
- One migration, `AddSessionCampaignEventFileTargets`, once `GameSession`
  (phase 4), `Campaign` (phase 3), and `Event` (phase 2) all exist —
  separate from the original `AddStoredFilesTable` migration.

`GameSystem` and `AppUser` already have image support planned
(`GameSystemIcon`/`GameSystemBackground`/`ProfilePicture` categories,
`GameSystemId`/`OwnerUserId` columns) — no further change needed there.

## New entities

### Public profile

**`UserSocialLink`** — table `UserSocialLinks` (many per user — Discord,
Twitter/X, personal site, etc.):

| Column | Type | Notes |
|---|---|---|
| `Id` | `Guid` | PK |
| `UserId` | `string` | FK → `AppUser`, cascade |
| `Label` | `string` | `[MaxLength(50)]` — e.g. "Discord", "Bluesky" |
| `Url` | `string` | `[MaxLength(500)]` |
| `SortOrder` | `int` | display ordering on the profile |
| `CreatedAt` | `DateTime` | |

Plain index on `UserId`.

### Campaigns & sessions

**`Campaign`** — table `Campaigns`:

```csharp
public class Campaign
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;       // [MaxLength(200)]
    public string? Description { get; set; }                 // [MaxLength(2000)]

    public Guid GameSystemId { get; set; }
    public GameSystem GameSystem { get; set; } = null!;

    public string GmUserId { get; set; } = string.Empty;
    public AppUser GmUser { get; set; } = null!;

    public DayOfWeek? RecurrenceDayOfWeek { get; set; }       // null = not recurring (manual scheduling only)
    public TimeOnly? RecurrenceTime { get; set; }

    public bool IsActive { get; set; } = true;                // false = disbanded
    public DateTime CreatedAt { get; set; }

    public ICollection<GameSession> Sessions { get; set; } = [];
    public ICollection<CampaignMember> Members { get; set; } = [];
}
```

**`GameSession`** — table `GameSessions`. `CampaignId == null` is the entire
signal for "this is a oneshot" — no separate `Type` discriminator; adding one
would be redundant with the FK.

```csharp
public class GameSession
{
    public Guid Id { get; set; }

    public Guid? CampaignId { get; set; }                     // null = oneshot
    public Campaign? Campaign { get; set; }

    // Denormalized from Campaign when CampaignId is set (copied at generation
    // time), set directly by the creator for a oneshot. Avoids a join for
    // every session-list/filter query.
    public Guid GameSystemId { get; set; }
    public GameSystem GameSystem { get; set; } = null!;
    public string GmUserId { get; set; } = string.Empty;
    public AppUser GmUser { get; set; } = null!;

    public string Title { get; set; } = string.Empty;         // [MaxLength(200)]
    public string? Description { get; set; }                  // [MaxLength(2000)]
    public string? Location { get; set; }                     // [MaxLength(300)] — address or VTT link

    public DateTime ScheduledAt { get; set; }
    public int? DurationMinutes { get; set; }
    public int? MaxPlayers { get; set; }

    public GameSessionStatus Status { get; set; } = GameSessionStatus.Scheduled;
    public DateTime? CancelledAt { get; set; }
    public string? CancelledByUserId { get; set; }
    public AppUser? CancelledByUser { get; set; }

    public DateTime CreatedAt { get; set; }

    public ICollection<SessionParticipant> Participants { get; set; } = [];
}
```

`Location`, `MaxPlayers`, `DurationMinutes` aren't named explicitly in any
user story but are minimal, low-risk additions a scheduling feature can't
really do without — flagging as an assumption rather than silently omitting.

**`CampaignMember`** — table `CampaignMembers` (persistent roster; players
who've joined the campaign, independent of any single occurrence):

| Column | Type | Notes |
|---|---|---|
| `Id` | `Guid` | PK |
| `CampaignId` | `Guid` | FK → `Campaign`, cascade |
| `UserId` | `string` | FK → `AppUser`, cascade |
| `JoinedAt` | `DateTime` | |

Unique index `(CampaignId, UserId)`.

**`SessionParticipant`** — table `SessionParticipants` (per-occurrence
attendance; for campaign sessions, rows are seeded from `CampaignMember` at
generation time — app logic, not a DB trigger):

| Column | Type | Notes |
|---|---|---|
| `Id` | `Guid` | PK |
| `GameSessionId` | `Guid` | FK → `GameSession`, cascade |
| `UserId` | `string` | FK → `AppUser`, cascade |
| `Status` | `SessionParticipantStatus` | string-converted |
| `JoinedAt` | `DateTime` | |

Unique index `(GameSessionId, UserId)`.

### Applications & invites

Same shape, two tables each, mirroring the `Campaign`/`GameSession(oneshot)`
split used elsewhere:

**`CampaignApplication`** / **`SessionApplication`**:

| Column | Type | Notes |
|---|---|---|
| `Id` | `Guid` | PK |
| `CampaignId` / `GameSessionId` | `Guid` | FK, cascade |
| `ApplicantUserId` | `string` | FK → `AppUser`, cascade |
| `Message` | `string?` | `[MaxLength(1000)]` |
| `Status` | `ApplicationStatus` | string-converted, default `Pending` |
| `ReviewedByUserId` | `string?` | FK → `AppUser`, `SetNull` |
| `ReviewedAt` | `DateTime?` | |
| `CreatedAt` | `DateTime` | |

Partial unique index `(CampaignId|GameSessionId, ApplicantUserId)` filtered
`WHERE "Status" = 'Pending'` — one open application at a time, re-applying
after rejection/withdrawal is allowed.

**`CampaignInvite`** / **`SessionInvite`**:

| Column | Type | Notes |
|---|---|---|
| `Id` | `Guid` | PK |
| `CampaignId` / `GameSessionId` | `Guid` | FK, cascade |
| `InvitedUserId` | `string` | FK → `AppUser`, cascade |
| `InvitedByUserId` | `string?` | FK → `AppUser`, `SetNull` |
| `Status` | `InviteStatus` | string-converted, default `Pending` |
| `CreatedAt` | `DateTime` | |
| `RespondedAt` | `DateTime?` | |

Partial unique index `(CampaignId|GameSessionId, InvitedUserId)` filtered
`WHERE "Status" = 'Pending'`.

### Comments

**`SessionComment`** — table `SessionComments`:

| Column | Type | Notes |
|---|---|---|
| `Id` | `Guid` | PK |
| `GameSessionId` | `Guid` | FK → `GameSession`, cascade |
| `AuthorUserId` | `string` | FK → `AppUser`, cascade |
| `Body` | `string` | `[MaxLength(2000)]`, required |
| `CreatedAt` | `DateTime` | |
| `EditedAt` | `DateTime?` | |

Plain index on `GameSessionId` for the list-comments-for-session query.
Unlimited comments per user per session — unlike `GameSystemReview` below,
there's no "one opinion per user" constraint here.

### Reviews & favorites

**`GameSystemReview`** — table `GameSystemReviews`. Combines the "rate a
game system" and "comment on a game" backlog stories into one row: a user
has at most one review per game system, consisting of a required score and
an optional free-text comment. (Originally modeled as two separate tables,
`GameSystemRating` + `GameSystemComment` — merged per user feedback: a game
system only needs *one* opinion per user, not a formal rating plus a
separate, unbounded side-thread of casual comments. `SessionComment` is
unaffected — an unbounded per-session thread is still the right shape there,
nobody "reviews" a single session occurrence the way they review a system.)

| Column | Type | Notes |
|---|---|---|
| `Id` | `Guid` | PK |
| `GameSystemId` | `Guid` | FK, cascade |
| `UserId` | `string` | FK → `AppUser`, cascade |
| `Score` | `int` | `HasCheckConstraint("CK_GameSystemReviews_Score", "\"Score\" BETWEEN 1 AND 5")` |
| `Body` | `string?` | `[MaxLength(2000)]` — optional comment alongside the score |
| `CreatedAt` | `DateTime` | |
| `UpdatedAt` | `DateTime` | |

Unique index `(GameSystemId, UserId)` — one review per user per system;
re-reviewing is an update, not a new row.

**`UserFavoriteGameSystem`** — table `UserFavoriteGameSystems`, pure join
table, composite PK (matches the `AppUserRole` precedent already in the
codebase):

| Column | Type | Notes |
|---|---|---|
| `UserId` | `string` | FK → `AppUser`, cascade, part of PK |
| `GameSystemId` | `Guid` | FK → `GameSystem`, cascade, part of PK |
| `CreatedAt` | `DateTime` | |

### Social

**`FriendRequest`** — table `FriendRequests`. The row itself doubles as the
friendship once accepted — no separate `Friendship` table. "My friends list"
= query `WHERE Status = 'Accepted' AND (RequesterUserId = @me OR
AddresseeUserId = @me)`.

| Column | Type | Notes |
|---|---|---|
| `Id` | `Guid` | PK |
| `RequesterUserId` | `string` | FK → `AppUser`, cascade |
| `AddresseeUserId` | `string` | FK → `AppUser`, cascade |
| `Status` | `FriendRequestStatus` | string-converted, default `Pending` |
| `CreatedAt` | `DateTime` | |
| `RespondedAt` | `DateTime?` | |

`HasCheckConstraint("CK_FriendRequests_NotSelf", "\"RequesterUserId\" <>
\"AddresseeUserId\"")`. Plain unique index on `(RequesterUserId,
AddresseeUserId)` catches an exact duplicate in one direction; the reverse
direction (B already requested A) is a service-layer check
(`BusinessValidationException`), not a DB constraint — a symmetric-pair
partial unique index needs a raw-SQL expression index that isn't worth the
complexity here.

### Events

**`Event`** — table `Events`:

| Column | Type | Notes |
|---|---|---|
| `Id` | `Guid` | PK |
| `Title` | `string` | `[MaxLength(200)]` |
| `Description` | `string?` | `[MaxLength(2000)]` |
| `Type` | `EventType` | string-converted |
| `StartAt` | `DateTime` | |
| `EndAt` | `DateTime?` | |
| `Location` | `string?` | `[MaxLength(300)]` |
| `CreatedByUserId` | `string?` | FK → `AppUser`, `SetNull` |
| `CreatedAt` | `DateTime` | |

**`EventAttendee`** — table `EventAttendees`, composite PK:

| Column | Type | Notes |
|---|---|---|
| `EventId` | `Guid` | FK → `Event`, cascade, part of PK |
| `UserId` | `string` | FK → `AppUser`, cascade, part of PK |
| `Status` | `EventAttendanceStatus` | string-converted |
| `CreatedAt` | `DateTime` | |

### Notifications & push

**`Notification`** — table `Notifications`:

| Column | Type | Notes |
|---|---|---|
| `Id` | `Guid` | PK |
| `RecipientUserId` | `string` | FK → `AppUser`, cascade |
| `Type` | `NotificationType` | string-converted, `[MaxLength(50)]` |
| `PayloadJson` | `string` | `HasColumnType("jsonb")` — shape depends on `Type`, app-level only |
| `IsRead` | `bool` | default `false` |
| `CreatedAt` | `DateTime` | |
| `PushStatus` | `PushDeliveryStatus` | string-converted, default `Pending` |
| `PushSentAt` | `DateTime?` | |
| `PushError` | `string?` | `[MaxLength(500)]` |

Indexes:
- `(RecipientUserId, CreatedAt)` — in-app inbox list, newest first.
- `(PushStatus)` filtered `WHERE "PushStatus" = 'Pending'` — fast worker
  polling queue scan.
- `(RecipientUserId, PushSentAt)` filtered `WHERE "PushStatus" = 'Sent'` —
  backs the "events pushed in the last N days" endpoint.

**`DeviceToken`** — table `DeviceTokens`:

| Column | Type | Notes |
|---|---|---|
| `Id` | `Guid` | PK |
| `UserId` | `string` | FK → `AppUser`, cascade |
| `Token` | `string` | `[MaxLength(500)]`, unique index |
| `Platform` | `DevicePlatform` | string-converted |
| `RegisteredAt` | `DateTime` | |
| `LastSeenAt` | `DateTime` | updated on re-registration/heartbeat |

Index on `UserId` (worker fans a `Notification` out to all of a recipient's
tokens).

## Cascade-delete summary

| FK column | On delete of parent | Rationale |
|---|---|---|
| `GameSession.CampaignId` | `Restrict` | a campaign shouldn't be hard-deletable while it has session history other players care about; use `IsActive = false` instead |
| `Campaign.GameSystemId`, `GameSession.GameSystemId` | `Restrict` | same reasoning; `GameSystem` is soft-deleted, never hard |
| `Campaign.GmUserId`, `GameSession.GmUserId` | `Restrict` | required owner FK; `AppUser` is GDPR-soft-deleted (scrubbed, row kept, per existing `DeleteAsync`), so this never actually fires in practice, but it documents that a campaign shouldn't vanish if it ever did |
| `StoredFile.CampaignId`, `StoredFile.EventId`, `StoredFile.GameSessionId` | `Cascade` | cover image/photos have no value once their parent is gone, matches `StoredFile.GameSystemId`'s existing cascade |
| `CampaignMember.*`, `SessionParticipant.*`, `*Application.*` (target FK), `*Invite.*` (target FK), `SessionComment.GameSessionId`, `GameSystemReview.GameSystemId`, `UserFavoriteGameSystem.*`, `EventAttendee.*` | `Cascade` | pure child rows with no value independent of the parent |
| `*ReviewedByUserId`, `*InvitedByUserId`, `*CancelledByUserId`, `Event.CreatedByUserId` | `SetNull` | audit/actor reference, matches `UserBan.BannedByUserId` precedent |
| `*.UserId` where the row is "this user's own data" (`UserSocialLink.UserId`, `CampaignMember`, `SessionParticipant`, `*Application.ApplicantUserId`, `*Invite.InvitedUserId`, `SessionComment.AuthorUserId`, `GameSystemReview.UserId`, `FriendRequest.*UserId`, `DeviceToken.UserId`, `Notification.RecipientUserId`, `UserFavoriteGameSystem.UserId`, `EventAttendee.UserId`) | `Cascade` | matches `RefreshToken.UserId`/`UserBan.UserId` precedent |

## Migration sequencing

FK dependencies force this rough order; each bullet is one or more
migrations that can land independently within the phase:

1. **`AppUser` extension** — `Bio` column, no dependencies, any time.
   **`GameSystem` extensions** — `CreatedByUserId` (fold into the
   soft-delete-plan.md migration if that lands first, otherwise its own
   migration).
2. **No dependencies beyond `AppUser`/`GameSystem`**: `GameSystemReview`,
   `UserFavoriteGameSystem`, `UserSocialLink`, `FriendRequest`,
   `DeviceToken`, `Event`, `EventAttendee`, `Notification`. Any order within
   this group.
3. **`Campaign`** (depends on `GameSystem`, `AppUser`).
4. **`GameSession`** (depends on `Campaign` (nullable), `GameSystem`,
   `AppUser`) + `CampaignMember` + `SessionParticipant`.
5. **Depends on `GameSession`/`Campaign`**: `CampaignApplication`,
   `SessionApplication`, `CampaignInvite`, `SessionInvite`, `SessionComment`.
6. **`StoredFiles` extension** — `GameSessionId`/`CampaignId`/`EventId`
   columns + `SessionPhoto`/`CampaignCover`/`EventCover` categories, once
   `AddStoredFilesTable` (file-uploads-plan.md) and phases 2–4 have all
   landed (needs `Event` from phase 2, `Campaign` from phase 3, `GameSession`
   from phase 4).

## Deliberately not modeled

- **Per-user declared availability** (`UserAvailability`) — considered and
  dropped. The backlog story ("see free slots in my calendar") only needs
  gaps in the user's *own* committed schedule, which is fully derivable from
  `SessionParticipant`/`GameSession`
  (`WHERE UserId = @me AND Status IN ('Confirmed', 'Attended')`) — no
  separate preference table needed. If a future story wants to match
  GMs/players by general weekly availability independent of actual bookings
  (e.g. "find me a GM who's usually free Thursday evenings"), that would
  justify reintroducing a table like this — nothing in the current backlog
  asks for it.
- **Session/game stats on a profile** — computed via aggregate queries
  (`COUNT(SessionParticipant WHERE UserId = @u AND Status = 'Attended')`,
  `COUNT(GameSystem WHERE CreatedByUserId = @u)`, etc.), not a stored stats
  table. Revisit only if these queries become a measured bottleneck.
- **Activity feed** — computed at read time: union recent `GameSession`
  (Scheduled/Completed), `Campaign` (created), `GameSystem` (created) rows
  where the actor is in the viewer's accepted `FriendRequest` set, ordered by
  `CreatedAt`/`ScheduledAt`. No `ActivityFeedItem` fan-out-on-write table —
  YAGNI until read-time aggregation is proven too slow at real scale.

## Open items for whoever implements a feature area

- Recurrence generation policy (how many weeks ahead, and what job/trigger
  runs it) is a service-layer decision, not a schema one — out of scope here.
- Firebase Admin SDK integration (credentials, the actual send call, retry
  policy for `PushStatus = 'Failed'`) belongs in the notifications feature's
  own implementation plan.
- Whether `GameSystemReview`'s aggregate (avg score, count) is computed on
  read or cached on `GameSystem` is an implementation choice for that
  feature's plan.
