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

## Releases

<!-- The release workflow writes this table from PR titles, which Markdown lint can reject. -->
<!-- markdownlint-disable -->
<!-- RELEASES_START -->

| Version | Date | Title | Blog post |
| ------- | ---- | ----- | --------- |
| [v0.1.26](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.26) | 2026-12-08 | fix(users): End the cookie session when an Admin loses the Admin Role | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-08-pr-197-fix-users-end-the-cookie-session-when-an-admin-loses-the-admin-role.md) |
| [v0.1.25](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.25) | 2026-12-07 | fix(auth): Remove Admin access when revalidation is Forbidden | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-195-fix-auth-remove-admin-access-when-revalidation-is-forbidden.md) |
| [v0.1.24](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.24) | 2026-12-07 | fix(workshop): Let the screenshot and UX reviews see Admin pages | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-193-fix-workshop-let-the-screenshot-and-ux-reviews-see-admin-pages.md) |
| [v0.1.23](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.23) | 2026-12-07 | fix(users): Load the Users page's data once per visit | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-179-fix-users-load-the-users-page-s-data-once-per-visit.md) |
| [v0.1.22](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.22) | 2026-12-07 | fix(auth): Revalidate Admin access in open interactive pages | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-180-fix-auth-revalidate-admin-access-in-open-interactive-pages.md) |
| [v0.1.21](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.21) | 2026-12-07 | docs(claude): Trim CLAUDE.md and move the script notes to factory/ | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-177-docs-claude-trim-claude-md-and-move-the-script-notes-to-factory.md) |
| [v0.1.20](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.20) | 2026-12-07 | feat(users): List Users with their Roles | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-165-feat-users-list-users-with-their-roles.md) |
| [v0.1.19](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.19) | 2026-12-07 | fix(workshop): Open a dashboard tab only when none is open | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-156-fix-workshop-open-a-dashboard-tab-only-when-none-is-open.md) |
| [v0.1.18](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.18) | 2026-12-07 | test(auth): Add a static rule against header-driven sign-in | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-154-test-auth-add-a-static-rule-against-header-driven-sign-in.md) |
| [v0.1.17](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.17) | 2026-12-07 | fix(workshop): Let a job with a new package reach the approver | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-152-fix-workshop-let-a-job-with-a-new-package-reach-the-approver.md) |

<!-- RELEASES_END -->
<!-- markdownlint-enable -->
