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
| [v0.1.124](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.124) | 2026-12-10 | refactor(workshop): Read a branch's changes once for the Gate's rules and shoot | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-10-pr-504-refactor-workshop-read-a-branch-s-changes-once-for-the-gate-s-rules-and-shoot.md) |
| [v0.1.123](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.123) | 2026-12-10 | refactor(users): Move the Users page's state and rules into UsersListModel | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-10-pr-502-refactor-users-move-the-users-page-s-state-and-rules-into-userslistmodel.md) |
| [v0.1.122](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.122) | 2026-12-10 | refactor(users): Register the Users page's handlers in one AddUsersPage step | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-10-pr-500-refactor-users-register-the-users-page-s-handlers-in-one-adduserspage-step.md) |
| [v0.1.121](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.121) | 2026-12-10 | refactor(users): Build each Management API error from its code in ManagementApiErrors | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-10-pr-490-refactor-users-build-each-management-api-error-from-its-code-in-managementapierrors.md) |
| [v0.1.120](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.120) | 2026-12-10 | refactor(workshop): Let clean.cs ask GitHub through IPullRequests | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-10-pr-488-refactor-workshop-let-clean-cs-ask-github-through-ipullrequests.md) |
| [v0.1.119](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.119) | 2026-12-10 | refactor(workshop): Let a Pipeline module make every decision behind job.cs | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-10-pr-486-refactor-workshop-let-a-pipeline-module-make-every-decision-behind-job-cs.md) |
| [v0.1.118](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.118) | 2026-12-10 | refactor(workshop): Let one Job folder module own every file of a Job | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-10-pr-484-refactor-workshop-let-one-job-folder-module-own-every-file-of-a-job.md) |
| [v0.1.117](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.117) | 2026-12-10 | refactor(users): Let Admin access decide each session's verdict | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-10-pr-482-refactor-users-let-admin-access-decide-each-session-s-verdict.md) |
| [v0.1.116](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.116) | 2026-12-10 | refactor(users): Let the Users and Roles cache load and refresh itself | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-10-pr-480-refactor-users-let-the-users-and-roles-cache-load-and-refresh-itself.md) |
| [v0.1.115](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.115) | 2026-12-10 | feat(workshop): Report a queued issue that already has a Job | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-10-pr-472-feat-workshop-report-a-queued-issue-that-already-has-a-job.md) |

<!-- RELEASES_END -->
<!-- markdownlint-enable -->
