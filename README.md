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
| [v0.1.154](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.154) | 2026-12-12 | chore(workshop): Apply the Workshop from mpaulosky/workshop v0.2.0 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-592-chore-workshop-apply-the-workshop-from-mpaulosky-workshop-v0-2-0.md) |
| [v0.1.153](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.153) | 2026-12-12 | fix(workshop): Bring a job's branch up again when its merge is refused as out of date | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-585-fix-workshop-bring-a-job-s-branch-up-again-when-its-merge-is-refused-as-out-of-date.md) |
| [v0.1.152](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.152) | 2026-12-12 | refactor(workshop): Keep the tests of a repository's own files in their own project | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-582-refactor-workshop-keep-the-tests-of-a-repository-s-own-files-in-their-own-project.md) |
| [v0.1.151](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.151) | 2026-12-12 | refactor(workshop): Make the engine the same bytes in every repository | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-580-refactor-workshop-make-the-engine-the-same-bytes-in-every-repository.md) |
| [v0.1.150](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.150) | 2026-12-12 | ci(security): Scan the C# and the workflows with CodeQL | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-574-ci-security-scan-the-c-and-the-workflows-with-codeql.md) |
| [v0.1.149](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.149) | 2026-12-12 | fix(workshop): Clear git's hook variables before checks.sh runs anything | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-573-fix-workshop-clear-git-s-hook-variables-before-checks-sh-runs-anything.md) |
| [v0.1.148](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.148) | 2026-12-12 | fix(workshop): Let a leading **/ in a protected path match the root's file too | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-572-fix-workshop-let-a-leading-in-a-protected-path-match-the-root-s-file-too.md) |
| [v0.1.147](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.147) | 2026-12-12 | fix(workshop): Make the spec-writer read-only and pass on only trusted issue text | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-12-pr-571-fix-workshop-make-the-spec-writer-read-only-and-pass-on-only-trusted-issue-text.md) |
| [v0.1.146](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.146) | 2026-12-12 | feat(workshop): Name the repository on its dashboard and give each repository its own port | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-568-feat-workshop-name-the-repository-on-its-dashboard-and-give-each-repository-its-own-port.md) |
| [v0.1.145](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.145) | 2026-12-11 | docs(workshop): Explain how to adopt the Workshop in another repository | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-561-docs-workshop-explain-how-to-adopt-the-workshop-in-another-repository.md) |

<!-- RELEASES_END -->
<!-- markdownlint-enable -->
