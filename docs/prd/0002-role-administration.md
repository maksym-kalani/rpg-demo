# Role administration — PRD 0002

- Feature: `role-administration`
- Status: Draft
- Related PRDs/SDDs: [Role administration SDD](../sdd/0003-role-administration.md); [Account access PRD](0001-account-access.md)

## Problem and desired outcome

Administrators need to add account permissions through roles.

## Users and scenarios

**US-0002:** As an administrator, I want to add roles to an account so that the account receives additional permissions.

- An administrator identifies an account by username.
- An administrator adds a role that the account does not have.
- A user obtains new access after a role addition.

## Scope

This story covers additive role assignment and assignment failures.
The available roles are Admin, Moderator, and User.
Admin includes the permissions available through Moderator and User access checks.
Moderator includes the permissions available through User access checks.

## Non-goals

- Role removal, replacement, or demotion.
- Custom roles or changes to role definitions.
- Immediate updates to existing access after role assignment.
- Automatic termination of existing sessions after role assignment.

## Business rules

- Only administrators can assign roles.
- The administrator identifies the target account by username.
- Assignment adds a role and leaves existing roles in place.
- The product accepts only Admin, Moderator, and User with these exact names.
- The product rejects assignment when the target account does not exist.
- The product rejects assignment when the account already has the role.
- A successful assignment does not immediately change existing access.
- New login or session renewal can include the added role.
- Assignment does not automatically end existing sessions.

## Acceptance criteria

| ID | Given / when | Expected observable result |
|---|---|---|
| US-0002-AC-01 | An administrator identifies an existing account and an available role that the account lacks. | The product adds the role and leaves existing roles in place. |
| US-0002-AC-02 | A person without administrator access requests assignment. | The product refuses assignment. |
| US-0002-AC-03 | An administrator identifies an account that does not exist. | The product reports that the account does not exist. |
| US-0002-AC-04 | An administrator supplies a role outside the available exact names. | The product rejects the role. |
| US-0002-AC-05 | An administrator assigns a role that the account already has. | The product reports the existing assignment without adding another assignment. |
| US-0002-AC-06 | Assignment fails, or the account continues with existing access after successful assignment. | Assignment failure produces an error. Successful assignment does not immediately update existing access or automatically end sessions. |
| US-0002-AC-07 | The account logs in or renews a session after successful assignment. | New access includes the account's current roles. |

## Confirmed decisions and precedents

| Decision | User-confirmed answer or explicitly adopted source section |
|---|---|
| Additive role administration has its own story. | The user confirmed this grouping for the retrospective migration. |

## Open questions

### Current behavior

- Adding a role does not change access already granted. Signing in again or renewing access uses current roles.
- An Admin can add a role to their own account or to a deleted account if the account does not already have that role.
- Role names must match the specified letter case. The product does not remove roles, demote users, or send a notice after assignment.

See the [role administration SDD](../sdd/0003-role-administration.md#contracts-and-access-control) for the source evidence.

### Product decisions

- Which current behavior should become approved product policy?
- Should role assignment immediately update existing access or require new access?
- Should administrators gain role removal or demotion capabilities?
- Should administrators assign roles to themselves or to deleted accounts?
- Should role names accept different letter cases?
- Should users receive notice when an administrator adds a role?
