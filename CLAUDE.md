# CLAUDE.md

This repository holds two things: the Auth0 Management App, a server-rendered Blazor Web App on .NET 11 that lets an
Admin manage the Users and Roles of one Auth0 Tenant, and the Workshop in `factory/`, the software factory that builds
it. `src/` and `tests/` hold the scaffold (a Home page, the AppHost and the first tests), and `factory/` holds
`checks.sh`, `config.json`, the Workshop library (`factory/src/Workshop/`), its scripts (`factory/bin/`) and their
tests; the planned layout is in `docs/CONTRIBUTING.md`.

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
/workshop run                                           # in Claude Code: work the queue, up to two jobs at once
factory/checks.sh                                       # every lint, build and fast test; what "ready to push" means
factory/checks.sh --merge                               # adds the slow tier (AppHost and E2E tests)
git config core.hooksPath .github/hooks                 # once per clone: the pre-push hook runs checks.sh
dotnet run factory/bin/job.cs -- list                   # the Workshop's jobs (new, move, show, list, queue, next, merge)
dotnet run factory/bin/gate.cs -- <issue> [--merge] [--push]  # gate .worktrees/<issue>; --merge adds the slow tier
dotnet run factory/bin/gate.cs -- --baseline            # on a clean main: record its test count for later gates
dotnet run factory/bin/route.cs -- <issue>              # reviewers and models from the job's intake.json
dotnet run factory/bin/shoot.cs -- <issue>              # screenshot the job's changed pages for the UI reviewer
dotnet run factory/bin/cost.cs -- <issue>               # what the job's agent runs cost, into cost.json
dotnet run factory/bin/clean.cs -- [--dry-run]          # delete merged branches and their clean worktrees
dotnet run factory/bin/dashboard.cs                     # the board of jobs, into factory/jobs/dashboard.html
dotnet run factory/bin/dashboard.cs -- --serve --open  # the same board, live on http://127.0.0.1:5090/, in the browser
dotnet build Auth0Management.slnx                       # build
dotnet test --project tests/<Project>/<Project>.csproj  # one test project
dotnet run --project src/UI                             # the app alone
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
- `job.cs queue`, `next`, `merge` and the moves that change an issue's label (to or from NeedsInfo and Escalated, and to
  Rejected or Merged) call GitHub through `gh api`, which
  fills `{owner}/{repo}` from the repository it runs in. Tests substitute `ICommandRunner`, `IIssueTracker` or
  `IPullRequests`; none calls gh.
- `job.cs merge <issue>` merges only an approved job's one open PR (branch `feature/<issue>-*` or `fix/<issue>-*`), only
  once every check run on its head finished green, marks a draft ready first, and squash-merges pinned to that head.
- `gate.cs` runs the main checkout's `checks.sh --in .worktrees/<issue>`, so a job can't weaken its own checks, and
  writes `gate.json` and `gate.log` to `factory/jobs/<issue>/`. Only `job.cs` moves a job. It also fails a branch whose
  first `src/` change comes before a `tests/` commit, that leaves a changed `src/` file under 80% line coverage, or that
  runs fewer tests than `main` did where the branch starts (`factory/jobs/main-tests.json`, from `gate.cs --baseline`).
  It fails a committed `*.received.*` snapshot, and a changed `*.verified.*` baseline unless intake flagged `ui`.
  It reads the job's `kind` from `intake.json`: refactor and test-fix jobs skip test-first, a refactor may not touch
  `tests/` and a test-fix may not touch `src/`.
- The Workshop's agents are `.claude/agents/workshop-*.md`. `AgentFilesTests` pins each one's model and tools: intake
  reads untrusted issue text, and the reviewers and approver read a diff grown from it, so none of them has a shell or
  Write. The orchestrator saves their answers (`intake.json`, `review-<reviewer>.json`) and the `review.diff` they read.
  The UX reviewer's one extra is its own Playwright MCP server (`@playwright/mcp` pinned, `--isolated --headless`),
  pointed at the job's app on its UX port; the UI reviewer reads `shoot.cs`'s screenshots.
- `.claude/skills/workshop/SKILL.md` is the orchestrator. Only a person starts it (`disable-model-invocation`): it
  spawns the agents, runs the scripts and saves the agents' answers, and never edits code or `job.json` itself.
- The scripts in `factory/bin/` are C# file-based apps, which turn reflection-based JSON off: list every type the
  Workshop serializes in `factory/src/Workshop/WorkshopJson.cs`. `factory/` never references `src/`.
- `shoot.cs` runs the job's app on its UI port (`browser` in `factory/config.json`: each job gets `portBase +
  portStride * issue`, plus 0 for the builder, 1 for UX and 2 for UI) and shoots each changed page in Light and Dark and
  each configured Palette to `factory/jobs/<issue>/shots/`. Playwright installs its own Chromium on first use; where it
  can't download one, set `WORKSHOP_CHROMIUM` to a Chromium on the machine. Playwright for .NET needs reflection-based
  JSON, so `shoot.cs` turns it back on; the Workshop library stays source-generated.
- `cost.cs` prices the transcripts of the agent runs `/workshop` named `#<issue> <role>`, found under Claude Code's
  `projects/<repo path with every non-alphanumeric as ->/*/subagents/` (in `CLAUDE_CONFIG_DIR`, or `~/.claude`), with
  `prices` in `factory/config.json`. A model with no price counts as $0 and is listed as `UNPRICED`; add it there.
- `dashboard.cs` writes `factory/jobs/dashboard.html` from every job's folder: a board with a column per stage and a card
  per job (round, the gate's and reviewers' verdicts, cost, elapsed time), a panel per job with its history and its
  Markdown and JSON files, the totals and the cost by agent role. It's one page with no scripts (a card opens its panel
  through `#job-<issue>`). `dashboard.cs -- --serve [port]` serves it on `http://127.0.0.1:5090/`, read afresh on each
  request and reloading every 5 seconds; `--open` also opens it in the default browser, and `/workshop run` starts it
  that way. With `--open`, a port another dashboard already serves isn't an error, and its page is opened only if no tab
  has loaded it in the last 90 seconds. Run `cost.cs` first for a job's cost to show.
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

## Git workflow (interim, until the Workshop defines it)

- Every change starts from an issue. Branches are `feature/{issue}-{slug}` or `fix/{issue}-{slug}`.
- Pull requests target `main`, include tests for what they change, and are merged by the maintainer.
- Commit subjects are `<type>(<scope>): <Summary>`, for example `feat(users): Add User search`.
