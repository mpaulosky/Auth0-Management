# Auth0 Management

A server-rendered Blazor Web App that lets an Admin manage the Users and Roles of one Auth0 Tenant, and the Workshop
that builds it.

- [Releases and release blog posts](https://mpaulosky.github.io/Auth0-Management/)
- [Contributing](docs/CONTRIBUTING.md)

## Management API

The app calls Auth0's Management API from the server with its own Machine to Machine application, separate from the
Regular Web Application that signs Admins in. Authorize that application for the Management API with only these
scopes:

| Scope | What the app uses it for |
| --- | --- |
| `read:users` | List the Tenant's Users and read their Profile Fields |
| `update:users` | Change a User's Profile Fields |
| `read:roles` | List the Tenant's Roles |
| `create:roles` | Create a Role |
| `read:role_members` | List the Users a Role is assigned to |
| `create:role_members` | Assign a Role to a User |
| `delete:role_members` | Remove a Role from a User |

Its settings come from user secrets or environment variables, never from the sign-in application's `Auth0:*` settings:

| Setting | Environment variable | Required |
| --- | --- | --- |
| `Auth0:Management:Domain` | `Auth0__Management__Domain` | Yes: the Tenant's host only, such as `my-tenant.us.auth0.com` |
| `Auth0:Management:ClientId` | `Auth0__Management__ClientId` | Yes |
| `Auth0:Management:ClientSecret` | `Auth0__Management__ClientSecret` | Yes |
| `Auth0:Management:Audience` | `Auth0__Management__Audience` | No: defaults to `https://{Domain}/api/v2/` |

## Admin revalidation

The app checks again, once per interval, that the signed-in Admin still holds the Admin Role in the Tenant: on each
open Admin page and on the requests of each cookie session. A shorter interval ends a removed Admin's access sooner, but
each check costs one Management API request.

| Setting | Environment variable | Required |
| --- | --- | --- |
| `AdminRevalidation:Interval` | `AdminRevalidation__Interval` | No: defaults to `00:10:00` (10 minutes); from `00:01:00` to `00:30:00`, validated at startup |

## Releases

<!-- The release workflow writes this table from PR titles, which Markdown lint can reject. -->
<!-- markdownlint-disable -->
<!-- RELEASES_START -->

| Version | Date | Title | Blog post |
| ------- | ---- | ----- | --------- |
| [v0.1.53](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.53) | 2026-12-08 | refactor(users): Say that overlapping removals can still pass the last-Admin guard | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-300-refactor-users-say-that-overlapping-removals-can-still-pass-the-last-admin-guard.md) |
| [v0.1.52](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.52) | 2026-12-08 | test(users): Tighten two Users tests left by #221 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-297-test-users-tighten-two-users-tests-left-by-221.md) |
| [v0.1.51](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.51) | 2026-12-08 | fix(users): Reword the last-Admin removal message without 'member' | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-291-fix-users-reword-the-last-admin-removal-message-without-member.md) |
| [v0.1.50](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.50) | 2026-12-08 | test(auth): Assert the antiforgery refusal in the guard's refused-token test | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-292-test-auth-assert-the-antiforgery-refusal-in-the-guard-s-refused-token-test.md) |
| [v0.1.49](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.49) | 2026-12-08 | fix(users): Skip blank member ids in the last-Admin guard | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-288-fix-users-skip-blank-member-ids-in-the-last-admin-guard.md) |
| [v0.1.48](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.48) | 2026-12-08 | fix(users): Keep the Users table when the reload after a Role change fails | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-284-fix-users-keep-the-users-table-when-the-reload-after-a-role-change-fails.md) |
| [v0.1.47](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.47) | 2026-12-08 | test(auth): Tighten the header sign-in guard's endpoint checks | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-279-test-auth-tighten-the-header-sign-in-guard-s-endpoint-checks.md) |
| [v0.1.46](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.46) | 2026-12-08 | fix(users): Age the Users and Roles cache by elapsed time and log a failed load | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-275-fix-users-age-the-users-and-roles-cache-by-elapsed-time-and-log-a-failed-load.md) |
| [v0.1.45](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.45) | 2026-12-08 | fix(users): End access when a Role change finds the caller's Admin Role gone | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-265-fix-users-end-access-when-a-role-change-finds-the-caller-s-admin-role-gone.md) |
| [v0.1.44](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.44) | 2026-12-08 | feat(users): Refuse to remove the Admin Role from its last member | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-264-feat-users-refuse-to-remove-the-admin-role-from-its-last-member.md) |

<!-- RELEASES_END -->
<!-- markdownlint-enable -->
