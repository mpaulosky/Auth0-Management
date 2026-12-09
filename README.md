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
| [v0.1.99](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.99) | 2026-12-09 | test(users): Re-wrap the in-memory Tenant's long lines and prove direct changes are never failed | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-429-test-users-re-wrap-the-in-memory-tenant-s-long-lines-and-prove-direct-changes-are-never-failed.md) |
| [v0.1.98](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.98) | 2026-12-09 | test(users): Move the Role change and Users page unit tests onto the in-memory Tenant | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-424-test-users-move-the-role-change-and-users-page-unit-tests-onto-the-in-memory-tenant.md) |
| [v0.1.97](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.97) | 2026-12-09 | test(users): Assert the token-failure test's Result before its Failure | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-420-test-users-assert-the-token-failure-test-s-result-before-its-failure.md) |
| [v0.1.96](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.96) | 2026-12-09 | refactor(users): Say why ChangeRoleHandler's write switch has a default arm | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-419-refactor-users-say-why-changerolehandler-s-write-switch-has-a-default-arm.md) |
| [v0.1.95](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.95) | 2026-12-09 | docs(rules): Use ChangeRoleCommand as the architecture rule's example | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-412-docs-rules-use-changerolecommand-as-the-architecture-rule-s-example.md) |
| [v0.1.94](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.94) | 2026-12-09 | test(users): Share one in-memory Tenant fake between Preview and the tests | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-413-test-users-share-one-in-memory-tenant-fake-between-preview-and-the-tests.md) |
| [v0.1.93](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.93) | 2026-12-09 | chore(workshop): Write the Workshop's pull request bodies with the /pr template | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-410-chore-workshop-write-the-workshop-s-pull-request-bodies-with-the-pr-template.md) |
| [v0.1.92](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.92) | 2026-12-09 | refactor(users): Merge assigning and removing a Role into one Role change module | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-404-refactor-users-merge-assigning-and-removing-a-role-into-one-role-change-module.md) |
| [v0.1.91](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.91) | 2026-12-09 | refactor(users): Move the Admin session's sign-in and cookie events out of UsersFeature | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-403-refactor-users-move-the-admin-session-s-sign-in-and-cookie-events-out-of-usersfeature.md) |
| [v0.1.90](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.90) | 2026-12-09 | refactor(users): Decide an Admin's loss of access in one Admin access module | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-397-refactor-users-decide-an-admin-s-loss-of-access-in-one-admin-access-module.md) |

<!-- RELEASES_END -->
<!-- markdownlint-enable -->
