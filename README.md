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
| [v0.1.79](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.79) | 2026-12-08 | refactor(users): List the Forbidden caller lookup among the ways Admin access ends | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-368-refactor-users-list-the-forbidden-caller-lookup-among-the-ways-admin-access-ends.md) |
| [v0.1.78](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.78) | 2026-12-08 | docs(workshop): Split protected-path work into its own manual-run issue | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-364-docs-workshop-split-protected-path-work-into-its-own-manual-run-issue.md) |
| [v0.1.77](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.77) | 2026-12-08 | fix(users): Log an Error when a Forbidden caller lookup ends an Admin's access | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-363-fix-users-log-an-error-when-a-forbidden-caller-lookup-ends-an-admin-s-access.md) |
| [v0.1.76](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.76) | 2026-12-08 | fix(workshop): Let the UI reviewer find the shot report and see the changed feature's pages | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-359-fix-workshop-let-the-ui-reviewer-find-the-shot-report-and-see-the-changed-feature-s-pages.md) |
| [v0.1.75](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.75) | 2026-12-08 | test(users): Say aria-disabled in the AssignButtonStates comment | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-360-test-users-say-aria-disabled-in-the-assignbuttonstates-comment.md) |
| [v0.1.74](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.74) | 2026-12-08 | fix(users): Drop the hover fill from an unusable Assign button | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-357-fix-users-drop-the-hover-fill-from-an-unusable-assign-button.md) |
| [v0.1.73](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.73) | 2026-12-08 | fix(users): Map a 404 without inexistent_user on a Role change to Role.NotFound | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-353-fix-users-map-a-404-without-inexistent-user-on-a-role-change-to-role-notfound.md) |
| [v0.1.72](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.72) | 2026-12-08 | feat(users): Record no ID token issue time when the Auth0 SDK rejects the token | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-347-feat-users-record-no-id-token-issue-time-when-the-auth0-sdk-rejects-the-token.md) |
| [v0.1.71](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.71) | 2026-12-08 | feat(preview): Fail the Users reload once after a Role change to a made-up User | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-349-feat-preview-fail-the-users-reload-once-after-a-role-change-to-a-made-up-user.md) |
| [v0.1.70](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.70) | 2026-12-08 | fix(users): Keep the User row stripes steady when the Role-change alert shows | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-343-fix-users-keep-the-user-row-stripes-steady-when-the-role-change-alert-shows.md) |

<!-- RELEASES_END -->
<!-- markdownlint-enable -->
