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
| [v0.1.107](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.107) | 2026-12-10 | refactor(users): Reword the sign-out exception in AdminSessionEvents' class summary | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-10-pr-449-refactor-users-reword-the-sign-out-exception-in-adminsessionevents-class-summary.md) |
| [v0.1.106](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.106) | 2026-12-10 | test(users): Pass only the Admin's Role lookups through the revalidating provider tests' substitute | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-10-pr-445-test-users-pass-only-the-admin-s-role-lookups-through-the-revalidating-provider-tests-substitute.md) |
| [v0.1.105](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.105) | 2026-12-10 | test(users): Say why the Admin access tests' Tenant leaves Ada out for User.NotFound | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-10-pr-444-test-users-say-why-the-admin-access-tests-tenant-leaves-ada-out-for-user-notfound.md) |
| [v0.1.104](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.104) | 2026-12-09 | test(users): Seed UsersPageRoleChangeTests' Tenant and stub from one seed | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-440-test-users-seed-userspagerolechangetests-tenant-and-stub-from-one-seed.md) |
| [v0.1.103](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.103) | 2026-12-09 | test(users): Put the signed-in Admin in the Admin Role in UsersPageRevalidationTests | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-441-test-users-put-the-signed-in-admin-in-the-admin-role-in-userspagerevalidationtests.md) |
| [v0.1.102](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.102) | 2026-12-09 | test(users): Give FixedErrors its own file and one source for its messages | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-436-test-users-give-fixederrors-its-own-file-and-one-source-for-its-messages.md) |
| [v0.1.101](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.101) | 2026-12-09 | refactor(users): Explain each part of the Admin session policy in one summary | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-435-refactor-users-explain-each-part-of-the-admin-session-policy-in-one-summary.md) |
| [v0.1.100](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.100) | 2026-12-09 | test(users): Move the Admin session unit tests onto the in-memory Tenant | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-431-test-users-move-the-admin-session-unit-tests-onto-the-in-memory-tenant.md) |
| [v0.1.99](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.99) | 2026-12-09 | test(users): Re-wrap the in-memory Tenant's long lines and prove direct changes are never failed | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-429-test-users-re-wrap-the-in-memory-tenant-s-long-lines-and-prove-direct-changes-are-never-failed.md) |
| [v0.1.98](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.98) | 2026-12-09 | test(users): Move the Role change and Users page unit tests onto the in-memory Tenant | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-424-test-users-move-the-role-change-and-users-page-unit-tests-onto-the-in-memory-tenant.md) |

<!-- RELEASES_END -->
<!-- markdownlint-enable -->
