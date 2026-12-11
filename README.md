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
| [v0.1.136](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.136) | 2026-12-11 | refactor(workshop): Have the builder reproduce a fix job's exact symptom and name the cause | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-541-refactor-workshop-have-the-builder-reproduce-a-fix-job-s-exact-symptom-and-name-the-cause.md) |
| [v0.1.135](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.135) | 2026-12-11 | refactor(workshop): Have the builder check review findings before applying them, and the approver rule on disputes | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-539-refactor-workshop-have-the-builder-check-review-findings-before-applying-them-and-the-approver-rule-on-disputes.md) |
| [v0.1.134](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.134) | 2026-12-11 | refactor(workshop): Review code on spec and standards axes, and grade tests that prove nothing as critical | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-537-refactor-workshop-review-code-on-spec-and-standards-axes-and-grade-tests-that-prove-nothing-as-critical.md) |
| [v0.1.133](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.133) | 2026-12-11 | docs(tests): Say what a test must prove, with C# examples, in the testing rules | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-535-docs-tests-say-what-a-test-must-prove-with-c-examples-in-the-testing-rules.md) |
| [v0.1.132](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.132) | 2026-12-11 | feat(workshop): Route the spec-writer's model by Kind and Risk | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-533-feat-workshop-route-the-spec-writer-s-model-by-kind-and-risk.md) |
| [v0.1.131](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.131) | 2026-12-11 | refactor(workshop): Run intake on Opus instead of Fable | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-531-refactor-workshop-run-intake-on-opus-instead-of-fable.md) |
| [v0.1.130](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.130) | 2026-12-11 | fix(workshop): File at most one follow-up issue per Job, and only for follow-ups that matter | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-529-fix-workshop-file-at-most-one-follow-up-issue-per-job-and-only-for-follow-ups-that-matter.md) |
| [v0.1.129](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.129) | 2026-12-10 | refactor(preview): Share the setup for running the app without a real Tenant | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-10-pr-514-refactor-preview-share-the-setup-for-running-the-app-without-a-real-tenant.md) |
| [v0.1.128](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.128) | 2026-12-10 | refactor(ui): Share Theme and Palette's HTTP and cookie side as a Display Preference | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-10-pr-512-refactor-ui-share-theme-and-palette-s-http-and-cookie-side-as-a-display-preference.md) |
| [v0.1.127](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.127) | 2026-12-10 | refactor(workshop): Read the board's Jobs through JobFolder and keep its tab rule apart | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-10-pr-510-refactor-workshop-read-the-board-s-jobs-through-jobfolder-and-keep-its-tab-rule-apart.md) |

<!-- RELEASES_END -->
<!-- markdownlint-enable -->
