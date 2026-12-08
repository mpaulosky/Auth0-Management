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
| [v0.1.30](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.30) | 2026-12-08 | fix(auth): Still sign out of Auth0 when Sign out is the request that finds a removal | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-209-fix-auth-still-sign-out-of-auth0-when-sign-out-is-the-request-that-finds-a-removal.md) |
| [v0.1.29](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.29) | 2026-12-08 | fix(users): Refuse an old Admin cookie replayed after a new sign-in | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-208-fix-users-refuse-an-old-admin-cookie-replayed-after-a-new-sign-in.md) |
| [v0.1.28](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.28) | 2026-12-08 | docs(users): Document the AdminRevalidation:Interval setting | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-205-docs-users-document-the-adminrevalidation-interval-setting.md) |
| [v0.1.27](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.27) | 2026-12-08 | feat(users): Revalidate an Admin with one Management API call | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-202-feat-users-revalidate-an-admin-with-one-management-api-call.md) |
| [v0.1.26](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.26) | 2026-12-08 | fix(users): End the cookie session when an Admin loses the Admin Role | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-197-fix-users-end-the-cookie-session-when-an-admin-loses-the-admin-role.md) |
| [v0.1.25](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.25) | 2026-12-07 | fix(auth): Remove Admin access when revalidation is Forbidden | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-195-fix-auth-remove-admin-access-when-revalidation-is-forbidden.md) |
| [v0.1.24](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.24) | 2026-12-07 | fix(workshop): Let the screenshot and UX reviews see Admin pages | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-193-fix-workshop-let-the-screenshot-and-ux-reviews-see-admin-pages.md) |
| [v0.1.23](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.23) | 2026-12-07 | fix(users): Load the Users page's data once per visit | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-179-fix-users-load-the-users-page-s-data-once-per-visit.md) |
| [v0.1.22](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.22) | 2026-12-07 | fix(auth): Revalidate Admin access in open interactive pages | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-180-fix-auth-revalidate-admin-access-in-open-interactive-pages.md) |
| [v0.1.21](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.21) | 2026-12-07 | docs(claude): Trim CLAUDE.md and move the script notes to factory/ | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-177-docs-claude-trim-claude-md-and-move-the-script-notes-to-factory.md) |

<!-- RELEASES_END -->
<!-- markdownlint-enable -->
