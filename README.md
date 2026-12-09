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
| [v0.1.93](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.93) | 2026-12-09 | chore(workshop): Write the Workshop's pull request bodies with the /pr template | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-410-chore-workshop-write-the-workshop-s-pull-request-bodies-with-the-pr-template.md) |
| [v0.1.92](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.92) | 2026-12-09 | refactor(users): Merge assigning and removing a Role into one Role change module | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-404-refactor-users-merge-assigning-and-removing-a-role-into-one-role-change-module.md) |
| [v0.1.91](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.91) | 2026-12-09 | refactor(users): Move the Admin session's sign-in and cookie events out of UsersFeature | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-403-refactor-users-move-the-admin-session-s-sign-in-and-cookie-events-out-of-usersfeature.md) |
| [v0.1.90](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.90) | 2026-12-09 | refactor(users): Decide an Admin's loss of access in one Admin access module | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-397-refactor-users-decide-an-admin-s-loss-of-access-in-one-admin-access-module.md) |
| [v0.1.89](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.89) | 2026-12-09 | chore(deps): Move to .NET SDK 11.0.101 and regenerate the lock files | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-09-pr-399-chore-deps-move-to-net-sdk-11-0-101-and-regenerate-the-lock-files.md) |
| [v0.1.88](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.88) | 2026-12-08 | feat(workshop): Add a skill that triages issues before they're queued | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-391-feat-workshop-add-a-skill-that-triages-issues-before-they-re-queued.md) |
| [v0.1.87](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.87) | 2026-12-08 | docs(workshop): Record the Aspire telemetry research | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-387-docs-workshop-record-the-aspire-telemetry-research.md) |
| [v0.1.86](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.86) | 2026-12-08 | feat(workshop): Screenshot the Users page's failed-Role-change alert | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-385-feat-workshop-screenshot-the-users-page-s-failed-role-change-alert.md) |
| [v0.1.85](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.85) | 2026-12-08 | test(users): Share one capturing logger in UI.Tests.Unit | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-380-test-users-share-one-capturing-logger-in-ui-tests-unit.md) |
| [v0.1.84](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.84) | 2026-12-08 | refactor(users): Name the subject of the SDK-handler sentence in AddUsersFeature's docs | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-378-refactor-users-name-the-subject-of-the-sdk-handler-sentence-in-addusersfeature-s-docs.md) |

<!-- RELEASES_END -->
<!-- markdownlint-enable -->
