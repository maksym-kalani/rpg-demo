# Kanban

This board records implementation status, not document approval.
All migrated PRDs and SDDs are Draft documents.
Existing tests are evidence sources, not proof that every complete user journey works.

## Done

| Story | Product requirements | Technical design | Evidence and limits |
|---|---|---|---|
| An admin adds account roles. | [PRD 0002](prd/0002-role-administration.md). | [SDD 0003](sdd/0003-role-administration.md). | Role assignment adds membership. It does not remove roles. |
| A signed-in user manages game-system entries. | [PRD 0003](prd/0003-game-system-management.md). | [SDD 0004](sdd/0004-game-system-management.md). | All recognized roles can create and replace entries. Only Admins can permanently delete them. |
| A signed-in user finds and views game systems. | [PRD 0004](prd/0004-game-system-discovery.md). | [SDD 0005](sdd/0005-game-system-discovery.md). | Name search, detail lookup, sort, and pages exist. |
| A signed-in user finds other accounts. | [PRD 0005](prd/0005-user-discovery.md). | [SDD 0006](sdd/0006-user-discovery.md). | Results expose email, roles, and account status to all recognized roles. |
| An admin disables and scrubs another account. | [PRD 0006](prd/0006-user-deletion.md). | [SDD 0007](sdd/0007-user-deletion.md). | The account and linked records remain. This is not complete erasure. |
| A moderator manages bans and reads their history. | [PRD 0007](prd/0007-user-moderation.md). | [SDD 0008](sdd/0008-user-moderation.md). | Actions require a lower-ranked target. Admins can also use these actions. |

## Partially implemented

| Story | Product requirements | Technical design | Remaining limit |
|---|---|---|---|
| A user registers, signs in, and manages account access. | [PRD 0001](prd/0001-account-access.md). | [SDD 0002](sdd/0002-account-access.md). | Account and session paths exist. Password recovery has no user-facing delivery channel. |

## Technical foundations

| Topic | Technical design | Status |
|---|---|---|
| Shared project standards. | [SDD 0001](sdd/0001-project-standards.md). | Existing conventions, with recorded differences in current code. |
| Shared list requests and results. | [SDD 0009](sdd/0009-shared-list-queries.md). | Catalog, users, and bans use the shared query helper. |
| API composition, access, errors, and logging. | [SDD 0010](sdd/0010-api-infrastructure.md). | Existing components, with recorded security and test limits. |
| C# code style checks. | [SDD 0011](sdd/0011-stylecop-enforcement.md). | Builds enforce selected rules in handwritten application and test code. Generated files are out of scope. |

## Backlog

| Story or capability | Notes |
|---|---|
| As a user, I want to log in via Google, Discord, or Telegram so that I don't need a separate password. | External-provider sign-in is not implemented. |
| As a user, I want to set up a public profile with a nickname, avatar, and links so that others can learn about me. | Profile editing and file upload are not implemented. |
| As a user, I want to attach photos to a session so that I can share memories from the game. | Session photo attachment is not implemented. |
| As a user, I want to leave a rating and review for a game system so that others can see my opinion. | Not implemented. [PRD 0008](prd/0008-game-system-ratings-and-reviews.md). Game system soft deletion must ship first. |
| As a GM, I want to create a campaign so that I can organize a series of sessions. | Not implemented. |
| As a user, I want to create a oneshot session so that I can find players for a one-time game. | Not implemented. |
| As a GM, I want to schedule recurring sessions for a campaign so that players know when we meet. | Not implemented. |
| As a player, I want to apply to join a campaign or oneshot so that the GM can review my request. | Not implemented. |
| As a GM, I want to review and resolve player applications so that I control who joins my game. | Not implemented. |
| As a GM, I want to invite a specific player to my game so that I can recruit players directly. | Not implemented. |
| As a user, I want to receive in-app notifications so that I know when something requires my attention. | Not implemented. |
| As a user, I want to see free slots in my calendar so that I can plan when I am available to play. | Not implemented. |
| As a user, I want to see my favorite games on my profile so that others know what I enjoy playing. | Not implemented. |
| As a user, I want to send a friend request to another user so that we can connect on the platform. | Not implemented. |
| As a user, I want to accept or decline a friend request so that I control who I'm connected with. | Not implemented. |
| As a user, I want to see my list of friends so that I can keep track of people I play with. | Not implemented. |
| As a user, I want to leave a comment on a game so that I can share thoughts beyond a formal review. | Not implemented. |
| As a user, I want to leave a comment on a session so that I can share notes or impressions after playing. | Not implemented. |
| As a user, I want to see stats about my sessions and games played on my profile so that I can track my activity. | Not implemented. |
| As a user, I want to mark a session as cancelled so that participants know it's not happening. | Not implemented. |
| As a user, I want to create or attend an event (meetup, festival, kickstarter) so that I can discover and join real-world TTRPG events. | Not implemented. |
| As a user, I want a feed of friend activity so that I stay up to date. The feed includes played sessions, planned sessions, added games, and created campaigns. | Not implemented. |
| Game system soft delete / restore. | [PRD 0009](prd/0009-game-system-soft-delete-restore.md). Current catalog deletion is physical and requires the Admin role. Restore is not implemented. Ship soft deletion before ratings and reviews or user lookup by ID. |
| Look up a user by ID. | Add a separate endpoint after game system soft deletion. This endpoint is not part of ratings and reviews. |
