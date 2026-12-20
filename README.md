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
| [v0.1.216](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.216) | 2026-12-20 | docs: Say manual-run is for work a person chooses to write, in triage-labels.md | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-20-pr-782-docs-say-manual-run-is-for-work-a-person-chooses-to-write-in-triage-labels-md.md) |
| [v0.1.215](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.215) | 2026-12-20 | chore(workshop): Work up to four jobs at once | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-20-pr-778-chore-workshop-work-up-to-four-jobs-at-once.md) |
| [v0.1.214](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.214) | 2026-12-20 | docs: Make CLAUDE.md's protected-paths rule match factory/triage.md | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-20-pr-779-docs-make-claude-md-s-protected-paths-rule-match-factory-triage-md.md) |
| [v0.1.213](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.213) | 2026-12-20 | docs: Bring CLAUDE.md's commands and Git workflow in line with the Workshop | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-20-pr-776-docs-bring-claude-md-s-commands-and-git-workflow-in-line-with-the-workshop.md) |
| [v0.1.212](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.212) | 2026-12-20 | docs(rules): Drop the Squad provenance line from testing.md | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-20-pr-774-docs-rules-drop-the-squad-provenance-line-from-testing-md.md) |
| [v0.1.211](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.211) | 2026-12-20 | chore(workshop): Reapply the Workshop v0.3.9 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-20-pr-768-chore-workshop-reapply-the-workshop-v0-3-9.md) |
| [v0.1.210](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.210) | 2026-12-18 | chore(workshop): Reapply the Workshop v0.3.7 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-18-pr-762-chore-workshop-reapply-the-workshop-v0-3-7.md) |
| [v0.1.209](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.209) | 2026-12-17 | chore(workshop): Reapply the Workshop v0.3.3 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-17-pr-759-chore-workshop-reapply-the-workshop-v0-3-3.md) |
| [v0.1.208](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.208) | 2026-12-17 | chore(workshop): Reapply the Workshop v0.3.1 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-17-pr-756-chore-workshop-reapply-the-workshop-v0-3-1.md) |
| [v0.1.207](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.207) | 2026-12-17 | docs(agents): Configure the engineering skills for this repository | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-17-pr-753-docs-agents-configure-the-engineering-skills-for-this-repository.md) |

<!-- RELEASES_END -->
<!-- markdownlint-enable -->
