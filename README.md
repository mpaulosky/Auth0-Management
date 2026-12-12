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
| [v0.1.168](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.168) | 2026-12-12 | chore(workshop): Reapply the Workshop v0.2.24 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-633-chore-workshop-reapply-the-workshop-v0-2-24.md) |
| [v0.1.167](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.167) | 2026-12-12 | chore(workshop): Reapply the Workshop v0.2.20 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-631-chore-workshop-reapply-the-workshop-v0-2-20.md) |
| [v0.1.166](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.166) | 2026-12-12 | chore(workshop): Reapply the Workshop v0.2.19 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-629-chore-workshop-reapply-the-workshop-v0-2-19.md) |
| [v0.1.165](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.165) | 2026-12-12 | chore(workshop): Reapply the Workshop at v0.2.18 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-627-chore-workshop-reapply-the-workshop-at-v0-2-18.md) |
| [v0.1.164](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.164) | 2026-12-12 | chore(workshop): Reapply the Workshop v0.2.16 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-624-chore-workshop-reapply-the-workshop-v0-2-16.md) |
| [v0.1.163](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.163) | 2026-12-12 | chore(workshop): Reapply the Workshop at v0.2.15 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-622-chore-workshop-reapply-the-workshop-at-v0-2-15.md) |
| [v0.1.162](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.162) | 2026-12-12 | chore(workshop): Reapply the Workshop at v0.2.14 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-618-chore-workshop-reapply-the-workshop-at-v0-2-14.md) |
| [v0.1.161](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.161) | 2026-12-12 | chore(workshop): Apply the Workshop from mpaulosky/workshop v0.2.11 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-615-chore-workshop-apply-the-workshop-from-mpaulosky-workshop-v0-2-11.md) |
| [v0.1.160](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.160) | 2026-12-12 | chore(workshop): Keep manual-run issues out of the queue with labels.exclusive | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-612-chore-workshop-keep-manual-run-issues-out-of-the-queue-with-labels-exclusive.md) |
| [v0.1.159](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.159) | 2026-12-12 | chore(workshop): Apply the Workshop from mpaulosky/workshop v0.2.10 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-609-chore-workshop-apply-the-workshop-from-mpaulosky-workshop-v0-2-10.md) |

<!-- RELEASES_END -->
<!-- markdownlint-enable -->
