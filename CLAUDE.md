# CLAUDE.md

This repository holds two things: the Auth0 Management App, a server-rendered Blazor Web App on .NET 11 that lets an
Admin manage the Users and Roles of one Auth0 Tenant, and the Workshop in `factory/`, the software factory that builds
it. The planned layout is in `docs/CONTRIBUTING.md`.

The app isn't a template, so don't write docs or code for "apps generated from it". A change to how work is done (checks,
agents, branch and PR process) goes into the Workshop, not the app.

@CONTEXT.md

## Standards

Coding rules live in `.claude/rules/` and load when you work on matching files: `csharp.md`, `blazor.md`,
`architecture.md` and `testing.md`. `docs/CODING_STANDARDS.md` indexes them for people. `.editorconfig` wins on
formatting and naming.

## Auth0 and the Management API

- Two Auth0 applications: a Regular Web Application signs Admins in (`Auth0:Domain`, `:ClientId`, `:ClientSecret`),
  and a separate Machine to Machine application calls the Management API (`Auth0:Management:Domain`, `:ClientId`,
  `:ClientSecret`). Never reuse the sign-in credentials for the Management API.
- The Machine to Machine application gets only `read:users`, `update:users`, `read:roles`, `create:roles`,
  `read:role_members`, `create:role_members` and `delete:role_members`. A feature that needs another scope adds it to the
  README's scope table.
- The app never changes a User's password, username or identifier, never creates or deletes Users, and never deletes
  Roles.
- Management API calls run on the server, inside a slice's handler, behind an interface tests can substitute. Its
  failures (not found, rate limited, a field Auth0 won't change) come back as a failed `Result` with a stable code, such
  as `"User.NotFound"` or `"Role.AlreadyExists"`.
- Access, refresh and Management API tokens stay on the server: never in the browser, the logs or `localStorage`.
- Credentials come from user secrets or environment variables (`Auth0__Domain` and so on). Never commit them.
- Never print a secret's value in a terminal or a session. To see what's configured, list names only, with
  `dotnet user-secrets list --project src/UI | sed -n 's/ = .*//p'` or `compgen -e` for environment variables. Don't
  mask values by key name: the key you didn't think of gets printed.
- Map the Auth0 role claim to `ClaimTypes.Role` once, at startup.
- Every page and endpoint that reads or changes Users or Roles requires the Admin policy (`[Authorize]`).
  `<AuthorizeView>` only shows or hides UI; it isn't a security boundary.
- Sign-in and sign-out redirect only to local URLs: check `returnUrl` with `Url.IsLocalUrl` or use `LocalRedirect`.

## Commands

The repo uses pnpm for Node tooling; npm is refused.

```bash
/workshop run                                           # in Claude Code: work the queue, up to four jobs at once
/workshop retro [since <issue or date>]                 # in Claude Code: count how the jobs went, suggest changes
/triage <issue>                                         # in Claude Code: propose splits, labels and blockers
factory/checks.sh                                       # every lint, build and fast test; what "ready to push" means
factory/checks.sh --merge                               # adds the slow tier (AppHost and E2E tests)
git config core.hooksPath .github/hooks                 # once per clone: the pre-push hook runs checks.sh
dotnet run --no-launch-profile factory/bin/job.cs -- list                  # the Workshop's jobs (new, move, show, list, queue, next, merge, sync)
dotnet run --no-launch-profile factory/bin/gate.cs -- <issue> [--merge] [--push]  # gate .worktrees/<issue>; --merge adds the slow tier
dotnet run --no-launch-profile factory/bin/gate.cs -- --baseline           # on a clean main: record its test count for later gates
dotnet run --no-launch-profile factory/bin/route.cs -- <issue>             # reviewers and models from the job's intake.json
dotnet run --no-launch-profile factory/bin/shoot.cs -- <issue>             # screenshot the job's changed pages for the UI reviewer
dotnet run --no-launch-profile factory/bin/cost.cs -- <issue>              # what the job's agent runs cost, into cost.json
dotnet run --no-launch-profile factory/bin/cost.cs -- --run <session id>   # what a /workshop run's orchestrator itself cost
dotnet run --no-launch-profile factory/bin/retro.cs -- [--since <issue>]   # count how the jobs went, for /workshop retro
dotnet run --no-launch-profile factory/bin/clean.cs -- [--dry-run]         # delete merged branches and their clean worktrees
dotnet run --no-launch-profile factory/bin/dashboard.cs                    # the board of jobs, into factory/jobs/dashboard.html
dotnet run --no-launch-profile factory/bin/dashboard.cs -- --serve --open  # the same board, live on its dashboard.port (5090), in the browser
dotnet test --project tests/<Project>/<Project>.csproj  # one test project
aspire run                                              # the app and the Aspire dashboard, over HTTPS
pnpm dlx markdownlint-cli2 <file>                       # lint a Markdown file with .markdownlint-cli2.jsonc
```

## Gotchas

- Run test projects one at a time. `dotnet test --solution` under Microsoft.Testing.Platform can report zero tests
  while the project runs pass.
- Tests never read your user secrets (`tests/Shared/` hides them), so they run as in CI. A test supplies its own settings;
  environment variables still apply. A new test project that starts the app includes `tests/Shared/*.cs`.
- Building the AppHost needs the Aspire CLI: `aspire` on `PATH`, or `dnx` (in the .NET SDK folder) so the build can run
  `dnx aspire.cli`. Without either it fails with ASPIRE009.
- Tests that start the AppHost pass `--DOTNET_LAUNCH_PROFILE=http`; otherwise the testing builder picks the `https`
  profile, which needs a developer certificate.
- `checks.sh` writes each test project's coverage to `TestResults/<Project>.cobertura.xml` and merges them with
  ReportGenerator (a local tool in `dotnet-tools.json`) into `TestResults/coverage/`; CI uploads that folder.
  It also writes `TestResults/summary.md` (each step, each test project from its `<Project>.trx`, the failed tests and
  coverage) as it exits, pass or fail; CI shows it on the run's page.
- The Workshop's agents are `.claude/agents/workshop-*.md`. `AgentFilesTests` pins each one's model and tools: intake
  and the spec-writer read untrusted issue text, and the reviewers and approver read a diff grown from it, so none of
  them has a shell or Write. The orchestrator saves their answers (`intake.json`, `spec.md`, `review-<reviewer>.json`)
  and the `review.diff` they read, and passes on only the owner's, members' and collaborators' comments.
  The UX reviewer's one extra is its own Playwright MCP server (`@playwright/mcp` pinned, `--isolated --headless`,
  Chromium), pointed at the job's app on its UX port; the UI reviewer reads `shoot.cs`'s screenshots.
- Both browser reviews run `preview/UI.Preview`, not the app: the app with a made-up Admin and made-up Users, so Admin
  pages show without an Auth0 Tenant. It signs in whoever asks, so it listens only on loopback and nothing publishes it.
  Preview and the integration tests share one in-memory Tenant, `InMemoryTenant` (`preview/UI.InMemory`), so a new
  `IManagementApi` member needs an answer there. They also share `InMemoryHost` there: the placeholder Auth0 settings
  and a made-up sign-in (`InMemorySignInHandler`) that builds the principal, each host saying only where its user comes
  from.
- `.claude/skills/workshop/SKILL.md` is the orchestrator. Only a person starts it (`disable-model-invocation`): it
  spawns the agents, runs the scripts and saves the agents' answers, and never edits code or `job.json` itself.
- `UI.Tests.E2E` starts the app through the AppHost and drives Chromium in Playwright's Docker image
  (`mcr.microsoft.com/playwright:v<version>-noble`, matching `Microsoft.Playwright`), so screenshots are the same bytes
  on every machine; `checks.sh --merge` needs a running Docker. `Snapshot.MatchAsync` compares a screenshot with
  `Snapshots/<name>.verified.png` and writes `<name>.received.png` on a mismatch; a person accepts a change by renaming
  it over the baseline. Bump the image tag in `BrowserServer.cs` with the package.
- Each merge to `main` publishes a Release and, through a pull request titled `[skip-release]` that merges itself, a
  blog post (`docs/plans/releases.md`). `.github/scripts/` generates the posts and the tables in `README.md` and
  `docs/index.html`, so don't edit those by hand. Label a pull request `semver:minor` or `semver:major` to bump more
  than the patch number.
- The Tailwind CLI writes `src/UI/wwwroot/css/app.css`, which git ignores; edit `src/UI/Styles/app.tailwind.css`.
- Notes on each Workshop script (`job.cs`, `gate.cs`, `shoot.cs`, `cost.cs`, `dashboard.cs`) are in
  `factory/CLAUDE.md`.
- The Workshop is applied from `mpaulosky/workshop` (`factory/workshop.json` names the version). Change its engine,
  agents, skills and `checks.sh` there and run its `reapply.sh` here, never by hand here: the next apply overwrites
  them. This repository's own parts are `factory/config.json`, `factory/triage.md`, `factory/review.md` (what the
  agents check in this app) and `factory/tests/Workshop.Tests.Repository/Config/`.

## Git workflow

- Every change starts from an issue. Branches are `feature/{issue}-{slug}` or `fix/{issue}-{slug}`.
- An issue that changes protected paths (`protectedPaths` in `factory/config.json`) names each one as an exact file,
  marked as protected, and is labelled `workshop` like any other when its author has write access. The builder changes
  them, and the Gate holds the push until a person gives a go-ahead. `manual-run`, without `workshop` and worked with
  `/workshop manual <n>`, is for work a person wants to write by hand; no path requires it.
- Pull requests target `main` and include tests for what they change. The maintainer merges the pull requests a
  person opens; a Workshop Job merges through `job.cs merge` once the approver approves it and its Merge Gate and
  its pull request's CI checks pass.
- Commit subjects are `<type>(<scope>): <Summary>`, for example `feat(users): Add User search`.

## Agent skills

### Issue tracker

Issues live in this repository's GitHub Issues and are handled with `gh`. See `docs/agents/issue-tracker.md`.

### Triage labels

The five triage roles map onto the Workshop's labels: `ready-for-agent` is `workshop` and `ready-for-human` is
`manual-run`. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: `CONTEXT.md` and `docs/adr/` at the root. See `docs/agents/domain.md`.
