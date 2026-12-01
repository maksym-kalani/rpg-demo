# User deletion — PRD 0006

- Feature: `user-deletion`
- Status: Draft
- Related PRDs/SDDs: [User deletion SDD](../sdd/0007-user-deletion.md), all sections; [User discovery PRD](0005-user-discovery.md), Business rules; [User moderation PRD](0007-user-moderation.md), Business rules.

## Problem and desired outcome

Admins need to stop normal account use while keeping linked records.

## Users and scenarios

**US-0006**

As an Admin, I want to delete another account so that I can stop its normal use while keeping linked records.

- An Admin deletes a User or Moderator account.
- An Admin deletes another Admin account.
- An Admin receives a rejection for self-deletion or an account that cannot be deleted again.

## Scope

- Administrative account deletion.
- Replacement or removal of selected account details.
- Removal of account permissions and password access.
- Withdrawal of active session renewal.
- Retention of the account record and linked history.

## Non-goals

- Self-service deletion or account restoration.
- Total erasure of account data, linked records, or backups.
- A legal compliance claim.
- A new retention or disclosure policy.
- A promise that every existing session stops immediately.

## Business rules

1. Only an Admin can delete an account through this operation.
2. An Admin cannot delete their own account. An Admin can delete another Admin.
3. The product distinguishes a missing account from an account that already has deleted status.
4. The product replaces username and email with values based on the account identifier. It removes the phone number.
5. The product removes the password and all assigned roles. It disables two-factor authentication and blocks normal password sign-in.
6. The product withdraws active session renewal. Existing access has further limits that this Draft does not treat as an immediate-stop guarantee.
7. The product marks the retained account as deleted. The account identifier and linked records remain.
8. Existing moderation history remains. Account deletion does not itself create or lift a moderation ban.
9. Normal directory results exclude deleted accounts. The current directory still permits an explicit deleted-account search by every recognized authenticated role.
10. A completed deletion does not establish total erasure. The future treatment of retained data remains open.

## Acceptance criteria

| ID | Given / when | Expected observable result |
|---|---|---|
| US-0006-AC-01 | A caller tries to delete another account. | Only an Admin can perform deletion. Another Admin is an allowed target. |
| US-0006-AC-02 | An Admin tries to delete their own account. | The product rejects self-deletion before it changes the account. |
| US-0006-AC-03 | An Admin selects a missing or already-deleted account. | The product reports a missing account or an already-deleted account, as applicable. It does not perform deletion again. |
| US-0006-AC-04 | An Admin completes deletion of a valid target. | The product replaces username and email with identifier-based values. It removes the phone number and marks the account as deleted. |
| US-0006-AC-05 | Deletion completes for a valid target. | The account has no password or assigned roles. The product disables two-factor authentication and blocks normal password sign-in. |
| US-0006-AC-06 | The target has active session renewal when deletion occurs. | The product withdraws that renewal. This criterion does not promise immediate rejection of every existing access session. |
| US-0006-AC-07 | Deletion completes for an account with linked records. | The account identifier, account record, and linked history remain. The product does not erase or restore those records. |

## Confirmed decisions and precedents

| Decision | User-confirmed answer or explicitly adopted source section |
|---|---|
| Only Admins can delete another account. | Current business behavior. |
| Deletion retains identifiers and linked records. | Current business behavior; retention policy remains open. |
| Deletion does not establish complete erasure or immediate termination of every access session. | Known limits of the current operation. |

## Open questions

### Current behavior

An Admin can delete another Admin but cannot delete their own account.
Deletion replaces the username and email address, removes the password and roles, and stops renewal for active sessions.
The account identifier and linked records remain. All recognized roles can request deleted accounts in the directory.
Deletion does not stop requests that are already running. The product does not guarantee an immediate cutoff when another request renews access during deletion.
The product has no self-service deletion, restoration, or complete erasure process.
See the [user deletion SDD](../sdd/0007-user-deletion.md#refresh-tokens-and-access-limits) for the source evidence.

### Product decisions

- Which retained records need removal, replacement, or a retention period?
- What should a future legal and operational erasure process cover?
- Should an Admin continue to have permission to delete another Admin?
- Should deleted accounts remain discoverable by ordinary Users?
- What access-stop guarantee should a future deletion process provide?
- Should the product later support self-service deletion or restoration?