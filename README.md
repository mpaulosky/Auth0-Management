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
| [v0.1.191](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.191) | 2026-12-14 | fix(users): Keep Name and Email on one line only while the Users table's region is narrow | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-14-pr-706-fix-users-keep-name-and-email-on-one-line-only-while-the-users-table-s-region-is-narrow.md) |
| [v0.1.190](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.190) | 2026-12-14 | chore(workshop): Reapply the Workshop v0.2.48 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-14-pr-704-chore-workshop-reapply-the-workshop-v0-2-48.md) |
| [v0.1.189](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.189) | 2026-12-14 | fix(users): Keep a User's Profile Fields out of the Management API failure log | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-14-pr-700-fix-users-keep-a-user-s-profile-fields-out-of-the-management-api-failure-log.md) |
| [v0.1.188](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.188) | 2026-12-14 | fix(users): Refuse a Role name or description over its length limit | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-14-pr-695-fix-users-refuse-a-role-name-or-description-over-its-length-limit.md) |
| [v0.1.187](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.187) | 2026-12-14 | feat(users): Let an Admin edit a User's Profile Fields | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-14-pr-693-feat-users-let-an-admin-edit-a-user-s-profile-fields.md) |
| [v0.1.186](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.186) | 2026-12-14 | chore(workshop): Reapply the Workshop v0.2.47 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-14-pr-691-chore-workshop-reapply-the-workshop-v0-2-47.md) |
| [v0.1.185](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.185) | 2026-12-14 | feat(users): Let an Admin create a Role | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-14-pr-687-feat-users-let-an-admin-create-a-role.md) |
| [v0.1.184](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.184) | 2026-12-14 | feat(profile): Show the signed-in User's summary above their claims | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-14-pr-684-feat-profile-show-the-signed-in-user-s-summary-above-their-claims.md) |
| [v0.1.183](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.183) | 2026-12-14 | fix(tests): Keep the test logger from throwing on a repeated state key | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-14-pr-683-fix-tests-keep-the-test-logger-from-throwing-on-a-repeated-state-key.md) |
| [v0.1.182](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.182) | 2026-12-14 | chore(workshop): Reapply the Workshop v0.2.45 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-14-pr-676-chore-workshop-reapply-the-workshop-v0-2-45.md) |

<!-- RELEASES_END -->
<!-- markdownlint-enable -->
