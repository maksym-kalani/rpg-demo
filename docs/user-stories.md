# User Stories Kanban

Follow the [specification lifecycle](features/README.md). This board is the single
source of delivery state; PRD and SDD review statuses are recorded separately in
the story's notes, with file paths, reviewed commit SHAs and human approval evidence.

Legend:

- **Done** — existing rows record historical implementation evidence. Newly completed work also requires executed verification of every acceptance criterion at a recorded commit.
- **Discovery** — PRD or SDD is being drafted/revised, or a material specification blocker remains.
- **PRD ready** — current PRD explicitly approved; SDD not yet approved.
- **SDD ready** — both current specifications explicitly approved, mutually consistent and unblocked.
- **Implementing** — approved design is being implemented.
- **Implementation plan exists** — legacy planning material only; not PRD/SDD approval or proof of completion.
- **Backlog** — idea captured; specification work has not started.

For each new or resumed feature, link its `prd.md` and `sdd.md` as available.
Record each document as `draft`, `approved` or `superseded`; an approval must identify
the exact source commit, human approver, date and decision evidence. A document edit
invalidates its prior approval; a PRD edit also requires downstream SDD review.
Do not infer approvals or fresh verification for the existing rows below.

## Done

| Story | Evidence / notes |
|---|---|
| As a user, I want to register and log in via email and password so that I can access the platform. | Implemented by `POST /api/auth/register` and `POST /api/auth/login` in `src/Unrolld.Api/Controllers/AuthController.cs`. |
| As an admin, I want to add game systems to the catalog so that users can log sessions against them. | Implemented by `POST /api/game-systems` in `src/Unrolld.Api/Controllers/GameSystemsController.cs`. |
| As a user, I want to search for games so that I can explore what systems are available. | Implemented by `GET /api/game-systems` using the paged query envelope. |
| As a user, I want to search for other users so that I can find people to play with. | Implemented as `GET /api/users`, available to every authenticated role (`RequireUser` policy). See `docs/plans/users-query-endpoint-plan.md`. |
| As an admin, I want to delete a user account so that I can remove accounts while staying GDPR compliant. | Implemented as `DELETE /api/users/{id}` (Admin only) in `UsersController.cs`. Soft delete that scrubs PII (username, email, password, roles) via `UsersService.DeleteAsync` while preserving the user's other resources. |

## Discovery

_No stories yet._

## PRD ready

_No stories yet._

## SDD ready

_No stories yet._

## Implementing

_No stories yet._

## Implementation plan exists

| Story | Plan / notes |
|---|---|
| As a user, I want to log in via Google, Discord, or Telegram so that I don't need a separate password. | Planned in `docs/plans/oauth-login-plan.md`. |
| As a user, I want to set up a public profile with a nickname, avatar, and links so that others can learn about me. | Partially covered by `docs/plans/file-uploads-plan.md` for profile picture upload. Nickname/profile links still need a dedicated profile plan. |
| As a user, I want to attach photos to a session so that I can share memories from the game. | Related upload infrastructure is planned in `docs/plans/file-uploads-plan.md`, but session photo attachment still needs a session-specific design. |

## Backlog

| Story | Notes |
|---|---|
| As a user, I want to leave a rating and review for a game system so that others can see my opinion. |  |
| As a GM, I want to create a campaign so that I can organize a series of sessions. |  |
| As a user, I want to create a oneshot session so that I can find players for a one-time game. |  |
| As a GM, I want to schedule recurring sessions for a campaign so that players know when we meet. |  |
| As a player, I want to apply to join a campaign or oneshot so that the GM can review my request. |  |
| As a GM, I want to review and resolve player applications so that I control who joins my game. |  |
| As a GM, I want to invite a specific player to my game so that I can recruit players directly. |  |
| As a user, I want to receive in-app notifications so that I know when something requires my attention. |  |
| As a user, I want to see free slots in my calendar so that I can plan when I am available to play. |  |
| As a user, I want to see my favorite games on my profile so that others know what I enjoy playing. |  |
| As a user, I want to send a friend request to another user so that we can connect on the platform. |  |
| As a user, I want to accept or decline a friend request so that I control who I'm connected with. |  |
| As a user, I want to see my list of friends so that I can keep track of people I play with. |  |
| As a user, I want to leave a comment on a game so that I can share thoughts beyond a formal review. |  |
| As a user, I want to leave a comment on a session so that I can share notes or impressions after playing. |  |
| As a user, I want to see stats about my sessions and games played on my profile so that I can track my activity. |  |
| As a user, I want to mark a session as cancelled so that participants know it's not happening. |  |
| As a user, I want to create or attend an event (meetup, festival, kickstarter) so that I can discover and join real-world TTRPG events. |  |
| As a user, I want to see my feed include friend activity such as played sessions, planned sessions, added games, and created campaigns so that I stay up to date. |  |

## Supporting work / related plans

These plans are not direct user stories from the board above, but support product capabilities or platform behavior:

| Area | Status / doc |
|---|---|
| User bans and ban history | Planned/implemented via `docs/plans/ban-feature-plan.md` and `src/Unrolld.Api/Controllers/BansController.cs`. |
| Universal paged query envelope | Planned/implemented via `docs/plans/query-envelope-plan.md`. Used by list/query endpoints. |
| Game system soft delete / restore | Planned in `docs/plans/soft-delete-plan.md`. |
| Username as primary identifier | Planned/verified via `docs/plans/username-primary-identifier-plan.md`. |
