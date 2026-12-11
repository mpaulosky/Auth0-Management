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
| [v0.1.142](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.142) | 2026-12-11 | docs(workshop): Say when the orchestrator's cost covers more than the run | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-553-docs-workshop-say-when-the-orchestrator-s-cost-covers-more-than-the-run.md) |
| [v0.1.141](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.141) | 2026-12-11 | refactor(workshop): Wait for merges in the background while the other job keeps moving | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-551-refactor-workshop-wait-for-merges-in-the-background-while-the-other-job-keeps-moving.md) |
| [v0.1.140](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.140) | 2026-12-11 | feat(workshop): Price the orchestrator's own tokens with cost --run | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-549-feat-workshop-price-the-orchestrator-s-own-tokens-with-cost-run.md) |
| [v0.1.139](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.139) | 2026-12-11 | refactor(workshop): Have /triage refuse workshop on an issue with protected files | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-547-refactor-workshop-have-triage-refuse-workshop-on-an-issue-with-protected-files.md) |
| [v0.1.138](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.138) | 2026-12-11 | feat(workshop): Escalate a job that changes humanPaths without running the approver | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-545-feat-workshop-escalate-a-job-that-changes-humanpaths-without-running-the-approver.md) |
| [v0.1.137](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.137) | 2026-12-11 | feat(workshop): Keep each Round's reviews and approval under rounds/&lt;round> | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-543-feat-workshop-keep-each-round-s-reviews-and-approval-under-rounds-round.md) |
| [v0.1.136](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.136) | 2026-12-11 | refactor(workshop): Have the builder reproduce a fix job's exact symptom and name the cause | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-541-refactor-workshop-have-the-builder-reproduce-a-fix-job-s-exact-symptom-and-name-the-cause.md) |
| [v0.1.135](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.135) | 2026-12-11 | refactor(workshop): Have the builder check review findings before applying them, and the approver rule on disputes | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-539-refactor-workshop-have-the-builder-check-review-findings-before-applying-them-and-the-approver-rule-on-disputes.md) |
| [v0.1.134](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.134) | 2026-12-11 | refactor(workshop): Review code on spec and standards axes, and grade tests that prove nothing as critical | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-537-refactor-workshop-review-code-on-spec-and-standards-axes-and-grade-tests-that-prove-nothing-as-critical.md) |
| [v0.1.133](https://github.com/mpaulosky/Auth0-Management/releases/tag/v0.1.133) | 2026-12-11 | docs(tests): Say what a test must prove, with C# examples, in the testing rules | [Post](https://github.com/mpaulosky/Auth0-Management/blob/main/docs/blogs/2026-12-11-pr-535-docs-tests-say-what-a-test-must-prove-with-c-examples-in-the-testing-rules.md) |

<!-- RELEASES_END -->
<!-- markdownlint-enable -->
