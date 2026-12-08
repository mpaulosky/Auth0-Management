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
| [v0.1.38](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.38) | 2026-12-08 | test(auth): Check header sign-in on every mapped page and endpoint | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-242-test-auth-check-header-sign-in-on-every-mapped-page-and-endpoint.md) |
| [v0.1.37](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.37) | 2026-12-08 | fix(workshop): Wait for the pushed head before merging, and keep an unfenced review | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-237-fix-workshop-wait-for-the-pushed-head-before-merging-and-keep-an-unfenced-review.md) |
| [v0.1.36](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.36) | 2026-12-08 | fix(users): Refuse a sign-in issued before the Admin Role was removed | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-235-fix-users-refuse-a-sign-in-issued-before-the-admin-role-was-removed.md) |
| [v0.1.35](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.35) | 2026-12-08 | docs(users): Correct two comments in the Users slice | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-229-docs-users-correct-two-comments-in-the-users-slice.md) |
| [v0.1.34](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.34) | 2026-12-08 | fix(auth): Tidy the comments, tests and blank-identifier guard of the Admin check | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-225-fix-auth-tidy-the-comments-tests-and-blank-identifier-guard-of-the-admin-check.md) |
| [v0.1.33](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.33) | 2026-12-08 | test(users): Tighten the Users list tests | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-226-test-users-tighten-the-users-list-tests.md) |
| [v0.1.32](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.32) | 2026-12-08 | fix(workshop): Mark a job merged when a person merges its pull request | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-222-fix-workshop-mark-a-job-merged-when-a-person-merges-its-pull-request.md) |
| [v0.1.31](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.31) | 2026-12-08 | fix(users): Tidy the Users page and its list | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-216-fix-users-tidy-the-users-page-and-its-list.md) |
| [v0.1.30](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.30) | 2026-12-08 | fix(auth): Still sign out of Auth0 when Sign out is the request that finds a removal | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-209-fix-auth-still-sign-out-of-auth0-when-sign-out-is-the-request-that-finds-a-removal.md) |
| [v0.1.29](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.29) | 2026-12-08 | fix(users): Refuse an old Admin cookie replayed after a new sign-in | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-208-fix-users-refuse-an-old-admin-cookie-replayed-after-a-new-sign-in.md) |

<!-- RELEASES_END -->
<!-- markdownlint-enable -->
