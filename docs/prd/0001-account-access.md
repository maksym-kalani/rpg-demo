# Account access — PRD 0001

- Feature: `account-access`
- Status: Draft
- Related PRDs/SDDs: [Account access SDD](../sdd/0002-account-access.md); [Role administration PRD](0002-role-administration.md)

## Problem and desired outcome

Users need account access and password recovery.
User-facing recovery delivery is not complete.

## Users and scenarios

**US-0001:** As a user, I want to create and manage account access so that I can use the product.

- A new user registers with a username, email address, and password.
- A returning user logs in with a username and password.
- A user renews or ends session renewal.
- A user changes a known password or requests password recovery.

## Scope

Registration, login, session renewal, session renewal limits, password changes, and password recovery belong to this story.
The requirements below record observed behavior and its limits.

## Non-goals

- Login through external identity services.
- Changes to usernames or email addresses.
- User-facing recovery delivery that the product does not yet provide.
- A guarantee that ending renewal immediately ends all existing access.
- Role removal or role administration.

## Business rules

- Registration requires an independent username, an email address, and a password.
- The product checks username and email uniqueness.
- Login uses the username, not a separate email login option.
- Password requirements apply to registration, password changes, and password resets.
- Repeated failed password checks can cause a temporary account lockout.
- The product reveals lockout and ban details at login only after a correct password check.
- Session renewal replaces the previous renewal credential.
- Reuse of a replaced renewal credential prevents further renewal for the account's active sessions.
- Ending renewal does not guarantee immediate termination of existing access.
- The product limits active session renewal and ends the oldest renewal rights first.
- A user can end renewal only for that user's own session.
- Password changes require the current password.
- Successful password changes and resets prevent further use of the account's previous active renewal credentials.
- Recovery requests use the account's email address.
- The ordinary recovery response does not state whether an account exists.
- User-facing recovery delivery remains incomplete. A successful request does not confirm delivery.
- Password reset requires valid recovery information and a new password.

## Acceptance criteria

| ID | Given / when | Expected observable result |
|---|---|---|
| US-0001-AC-01 | A new user submits valid registration information. | The product creates the account and returns access credentials. The username can differ from the email address. |
| US-0001-AC-02 | Registration information has a duplicate username, duplicate email address, or invalid password. | The product rejects registration and identifies the applicable failure. |
| US-0001-AC-03 | A user submits login information. | Correct username and password permit login. Incorrect information produces a general login failure. |
| US-0001-AC-04 | A locked or banned account attempts login. | The product refuses login. Only a correct password permits disclosure of lockout or ban details. |
| US-0001-AC-05 | A user renews a session or submits an unusable renewal credential. | Valid renewal returns replacement credentials. Unusable renewal fails. Reuse of a replaced credential prevents other active renewal for the account. |
| US-0001-AC-06 | New session renewal rights exceed the active session limit. | The oldest active renewal rights end first. Existing access does not necessarily end immediately. |
| US-0001-AC-07 | An authenticated user ends session renewal. | The user's own active renewal credential stops working. Another user's credential cannot be ended. Unusable credentials produce a failure. |
| US-0001-AC-08 | An authenticated user requests a password change. | A correct current password and acceptable new password permit the change. Previous active renewal credentials stop working. |
| US-0001-AC-09 | A user requests recovery for a valid email address. | The ordinary response does not reveal account existence. The response does not promise user-facing delivery. |
| US-0001-AC-10 | A user submits recovery information and a new password. | Valid information permits reset and ends previous active renewal rights. Invalid information or an unacceptable password prevents reset. |
| US-0001-AC-11 | A user lacks valid authentication or repeatedly supplies a wrong current password. | Password change and session renewal termination require authentication. Wrong current passwords prevent changes and can cause temporary lockout. |

## Confirmed decisions and precedents

| Decision | User-confirmed answer or explicitly adopted source section |
|---|---|
| One story covers registration, login, sessions, password change, and recovery. | The user confirmed this grouping for the retrospective migration. |
| Role administration remains a separate story. | The user confirmed a separate additive-role story. |

## Open questions

### Current behavior

- Ending a session prevents its renewal. It does not end access that the session already grants.
- By default, one account can have five active sessions that can renew. Access lasts 15 minutes, and a renewal credential lasts seven days.
- Five failed password checks can cause a 15-minute lockout. A password reset does not clear that lockout.
- Registration and sign-in have no explicit password length maximum. Password change and reset limit their password fields to 128 characters.
- Recovery has no user-facing delivery. It does not require a confirmed email address or explicitly reject banned or deleted accounts.
- Registration gives different errors for a duplicate username and a duplicate email address.

See the [account access SDD](../sdd/0002-account-access.md#contracts-and-access-control) for the source evidence.

### Product decisions

- Which current behavior should become approved product policy?
- Which recovery delivery channel and delivery failure experience should users receive?
- Should ending a session immediately end existing access, or only prevent renewal?
- Which session limit, renewal lifetime, lockout duration, and failed-attempt limit should become product policy?
- Should password reset clear an account lockout?
- Should all password operations accept the same password lengths?
- Should recovery remain available for banned or deleted accounts?
- Should users receive confirmation before the product accepts an email address for recovery?
- Should the product hide duplicate registration details to reduce account discovery?
