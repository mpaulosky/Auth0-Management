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
| [v0.1.67](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.67) | 2026-12-08 | refactor(users): Reword the last-Admin line of RemoveRoleHandler's XML doc | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-337-refactor-users-reword-the-last-admin-line-of-removerolehandler-s-xml-doc.md) |
| [v0.1.66](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.66) | 2026-12-08 | fix(users): Make the reload-failure message say to reload the page | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-334-fix-users-make-the-reload-failure-message-say-to-reload-the-page.md) |
| [v0.1.65](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.65) | 2026-12-08 | test(auth): Put the call under Act in the constrained route parameter test | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-329-test-auth-put-the-call-under-act-in-the-constrained-route-parameter-test.md) |
| [v0.1.64](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.64) | 2026-12-08 | fix(users): Record an Admin removal when the caller lookup is Forbidden | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-321-fix-users-record-an-admin-removal-when-the-caller-lookup-is-forbidden.md) |
| [v0.1.63](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.63) | 2026-12-08 | fix(users): Keep the Role button focusable and put the change alert near its row | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-322-fix-users-keep-the-role-button-focusable-and-put-the-change-alert-near-its-row.md) |
| [v0.1.62](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.62) | 2026-12-08 | fix(users): Make the disabled Remove button clearer in the Light Theme | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-318-fix-users-make-the-disabled-remove-button-clearer-in-the-light-theme.md) |
| [v0.1.61](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.61) | 2026-12-08 | test(users): Use a typed outcome in UsersAndRolesCacheTests | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-316-test-users-use-a-typed-outcome-in-usersandrolescachetests.md) |
| [v0.1.60](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.60) | 2026-12-08 | refactor(users): Wrap the long caller-check lines in the Role handlers | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-315-refactor-users-wrap-the-long-caller-check-lines-in-the-role-handlers.md) |
| [v0.1.59](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.59) | 2026-12-08 | test(users): Use a typed case in the lost-Admin revalidation theory | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-313-test-users-use-a-typed-case-in-the-lost-admin-revalidation-theory.md) |
| [v0.1.58](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.58) | 2026-12-08 | test(auth): Say which guard failure endpoints receive a request | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-311-test-auth-say-which-guard-failure-endpoints-receive-a-request.md) |

<!-- RELEASES_END -->
<!-- markdownlint-enable -->
