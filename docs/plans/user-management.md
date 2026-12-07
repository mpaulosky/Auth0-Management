# User management, from the Articles app

**Goal:** an Admin manages the Tenant's Users and Roles here as they can in Articles.

**Source:** `Articles/src/Web`, mainly `Components/Features/UserManagement/`. We copy its behavior, not its files: its
libraries and conventions differ from this repository's rules.

## What Articles does

| Part | Behavior |
| --- | --- |
| Manage Roles (`/admin/users`, Admins only) | Lists every User with name, email and Roles; a button per Role adds or removes it |
| Management API client | Machine to Machine application, one cached token |
| Cache | Users and Roles cached in memory (30 seconds) and Redis (2 minutes); cleared after a change |
| Rate limits | Looks up each User's Roles, at most 5 at a time |
| Profile (`/profile`) | Name, email, user ID, picture and Roles, then every claim |
| Menu | "Manage Roles" for Admins |

Articles can't create a Role or edit a User's Profile Fields. This app is meant to do both (`CONTEXT.md`), so they're
Part 2 below.

## What changes on the way over

| Articles | Here | Why |
| --- | --- | --- |
| MyMediator | One handler class per use case | No mediator without an ADR |
| `Result` with a message | `Result` with a stable code, such as `User.NotFound` | Repository rule |
| Shows exception messages on the page | A readable message per code; details go to the log | Auth0 errors can hold internals |
| Treats any claim ending in `roles` as Roles | Only the claim in `Auth0:RoleClaimType` | Otherwise a stray claim could grant Admin |
| Logs every claim at sign-in | Not copied | Claims are personal data |
| Its own authentication state provider | Not copied | `RoleClaimsTransformation` already does this |
| `[Authorize(Roles = "Admin")]` | The Admin policy | Repository rule |

## Decisions

Approved 2026-12-07.

1. **Cache in memory only.** The app runs as one instance, so Redis would add a service for no gain.
2. **Look up members per Role, not Roles per User.** One call per Role instead of one per User. With a handful of Roles
   and many Users, this stays far inside Auth0's rate limit. The page shows the same thing.
3. **An Admin can't remove their own `Admin` Role.** Articles allows it, which can leave a Tenant with no Admin.
4. **Do Part 2** (create a Role, edit Profile Fields) after Part 1.
5. **`/admin/users` replaces the placeholder `/admin` page.**

## Design

- One slice, `src/UI/Components/Features/Users/`: the page, requests, handlers, validators and `AddUsersFeature()`.
- One boundary interface over the Management API, in the app's own types, so handlers and the page are tested with a
  substitute. Its one real implementation wraps `Auth0.ManagementApi` (new package, 10.6.0 as in Articles).
- Settings: `Auth0:Management:Domain`, `:ClientId`, `:ClientSecret`, `:Audience`, bound and validated at startup. The
  AppHost passes them to the app. The token stays on the server.
- Failures: `User.NotFound`, `Role.NotFound`, `Role.AlreadyExists`, `ManagementApi.RateLimited`,
  `ManagementApi.Forbidden` (a missing scope) and `ManagementApi.Unavailable`.
- The Users page is the app's first `InteractiveServer` page.
- Tests use placeholder settings and a substituted boundary. Nothing in CI calls Auth0.

## Jobs

Each is one issue and one pull request. Each builds on the one before, so **label one `workshop` only after the previous
one has merged**.

### Part 1: what Articles does

| # | Job | Done when | Stops for you |
| --- | --- | --- | --- |
| 1 | Connect to the Management API | The boundary lists Users, Roles and Role members and returns the failure codes; settings are validated; the README has a scope table | Yes: new package, token handling |
| 2 | List Users with their Roles | An Admin sees them at `/admin/users`, with loading, empty and error states; the menu says "Manage Roles"; others are refused | Yes: the Admin pages and menu change |
| 3 | Assign and remove Roles | The buttons work and the list refreshes; your own `Admin` button is disabled and the handler refuses it | Likely |
| 4 | Cache Users and Roles | A repeat visit makes no call; a change clears the cache; simultaneous misses fetch once | No |
| 5 | Show a summary on Profile | Name, email, user ID, picture and Roles above the claims; sign-in asks for the `email` scope | Yes: sign-in change |

### Part 2: beyond Articles

| # | Job | Done when |
| --- | --- | --- |
| 6 | Create a Role | An Admin creates one; a duplicate name shows `Role.AlreadyExists` |
| 7 | Edit a User's Profile Fields | The six fields can be changed; a field Auth0 won't change is explained; nothing else is editable |

## Your part

- **Check the Machine to Machine application** is authorized for the Management API with exactly `read:users`,
  `update:users`, `read:roles`, `create:roles`, `read:role_members`, `create:role_members` and `delete:role_members`.
  The four settings are already in your user secrets; the scopes can't be checked from here.
- **Look at each new page signed in.** The Workshop's UI and UX reviewers don't sign in, so they can't see Admin pages.
- **CI secret names:** `TEST_ENV` names them `Auth0Management__*`, but the app reads `Auth0__Management__*`. Tests don't
  need them, so rename or delete them when convenient.

## Limits

- Auth0's user list stops at 1,000 Users. Past that the page needs search, which Articles doesn't have either.
- A removed Admin Role ends your access on your first request after the app next checks, within
  `AdminRevalidation:Interval`, or at once if the app has already found the removal; that request signs you out of the
  app. A newly granted Role takes effect at your next sign-in.
- Articles also planned a 30-second auto-refresh but never built it; it isn't included.
