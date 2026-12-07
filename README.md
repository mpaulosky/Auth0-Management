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
| [v0.1.19](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.19) | 2026-12-07 | fix(workshop): Open a dashboard tab only when none is open | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-156-fix-workshop-open-a-dashboard-tab-only-when-none-is-open.md) |
| [v0.1.18](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.18) | 2026-12-07 | test(auth): Add a static rule against header-driven sign-in | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-154-test-auth-add-a-static-rule-against-header-driven-sign-in.md) |
| [v0.1.17](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.17) | 2026-12-07 | fix(workshop): Let a job with a new package reach the approver | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-152-fix-workshop-let-a-job-with-a-new-package-reach-the-approver.md) |
| [v0.1.16](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.16) | 2026-12-07 | fix(workshop): Run the dashboard's port tests alone | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-150-fix-workshop-run-the-dashboard-s-port-tests-alone.md) |
| [v0.1.15](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.15) | 2026-12-07 | feat(users): Connect to the Management API | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-144-feat-users-connect-to-the-management-api.md) |
| [v0.1.14](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.14) | 2026-12-07 | test(auth): Prove the type name escaping in the handler rule | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-146-test-auth-prove-the-type-name-escaping-in-the-handler-rule.md) |
| [v0.1.13](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.13) | 2026-12-07 | test(auth): Guard other header-driven sign-in paths in the app | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-141-test-auth-guard-other-header-driven-sign-in-paths-in-the-app.md) |
| [v0.1.12](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.12) | 2026-12-07 | fix(workshop): Unblock the checks: dashboard shutdown and shellcheck 0.12 | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-138-fix-workshop-unblock-the-checks-dashboard-shutdown-and-shellcheck-0-12.md) |
| [v0.1.11](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.11) | 2026-12-07 | test(auth): Pick the handler fixture by its full name | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-134-test-auth-pick-the-handler-fixture-by-its-full-name.md) |
| [v0.1.10](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.10) | 2026-12-07 | test(auth): Merge the duplicate authentication handler rule helpers | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-07-pr-130-test-auth-merge-the-duplicate-authentication-handler-rule-helpers.md) |

<!-- RELEASES_END -->
<!-- markdownlint-enable -->
