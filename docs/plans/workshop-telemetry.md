# Research: Aspire telemetry for the Workshop

Status: research note for further investigation, written 2026-12-08. It is not an approved design and nothing is built.

**Question.** Can we add Aspire telemetry (logs, metrics, traces) to the Workshop, to improve the quality and flow of
its work? Are there examples to draw on?

## Short answer

- **Viable: yes.** The Workshop's scripts can send OpenTelemetry (OTLP) data. Claude Code, which runs the agents, can
  export its own. The Aspire dashboard can receive both, without an AppHost.
- **Worth it for flow and quality: only a little.** The job files in `factory/jobs/` already answer most flow questions.
  The biggest gaps are history that the Workshop itself overwrites. Telemetry would not bring back what was never kept.
- **Where telemetry does help:** seeing inside one agent run (model requests, tool calls, failures, retries, waits).
- **Where Aspire stops:** the dashboard can keep data across restarts, but it is a development viewer. It is not a
  long-term store and, as far as its docs show, has no way to report trends across jobs.

Recommendation: keep more in the job files first. Then try Claude Code's own telemetry in the standalone dashboard on one
job. Don't instrument the scripts or add a Workshop AppHost yet.

## What could emit telemetry

| Part | What it is | How it could emit | Effort |
| --- | --- | --- | --- |
| Agents (intake, spec-writer, builder, reviewers, approver) | Claude Code subagents | Claude Code's built-in OpenTelemetry export | Settings only |
| Orchestrator (`.claude/skills/workshop/SKILL.md`) | The main Claude Code session | The same export | Settings only |
| `factory/bin/*.cs` | Short-lived C# file-based apps over `factory/src/Workshop` | OpenTelemetry .NET SDK, written by us | Code, tests, packages |
| `factory/checks.sh` | Bash | Nothing built in. It could write step timings to a file for `gate.cs` to read | Small script change |
| The preview host and tests | The app itself | Already wired in `src/ServiceDefaults`, which exports only when `OTEL_EXPORTER_OTLP_ENDPOINT` is set | None |

## What Claude Code exports

Source for this section unless stated: [Claude Code monitoring][cc-mon] (first-party). The installed version here was
2.1.339.

### How it is enabled

Export is off by default. It needs `CLAUDE_CODE_ENABLE_TELEMETRY=1` and an exporter per signal (`OTEL_METRICS_EXPORTER`,
`OTEL_LOGS_EXPORTER`). Traces are beta and also need `CLAUDE_CODE_ENHANCED_TELEMETRY_BETA=1` and
`OTEL_TRACES_EXPORTER`.

The repository cannot turn it on. Claude Code ignores the enabling, endpoint and content variables in
`.claude/settings.json` and `.claude/settings.local.json` ([settings reference][cc-settings]). Each person sets them in
their shell or user settings, or an administrator sets managed settings. A small launch script that sets the variables
and then starts `claude` would work for one repository.

### What it sends

- **Metrics:** sessions, lines of code, commits, pull requests, cost, tokens, edit-tool decisions and active time.
- **Events (OTLP logs):** among others, `api_request` (model, cost, tokens, duration, time to first response),
  `api_error`, `tool_result` (tool, success, duration, error type), `tool_decision`, `subagent_completed` (duration,
  tool-call count, model), hook and compaction events.
- **Traces (beta):** a `claude_code.interaction` span per turn, with model-request and tool spans under it. A
  subagent's spans nest under the parent's Agent tool span.
- **Useful attributes:** `session.id`, `model`, `effort`, `query_source` (main or subagent), `agent_id`,
  `parent_agent_id`, `tool_use_id`, `duration_ms`.

### Can subagents be told apart and tied to a job?

Partly. This is the main catch.

- Each subagent's events and spans carry its own `agent_id`.
- The Workshop's agents are project-defined, so their names appear as `custom` in `agent.name` and `agent_type`. Real
  names need `OTEL_LOG_TOOL_DETAILS=1`, which also exports full Bash commands and tool inputs. Don't set it.
- The run description `#<issue> <role>` is not a documented telemetry attribute.
- `OTEL_RESOURCE_ATTRIBUTES` is set once per session, and one `/workshop run` session works several jobs, two at a time.
  So it cannot carry the issue number.
- A join looks possible outside the telemetry. Claude Code stores each subagent as `agent-{agentId}.jsonl` with a
  `.meta.json` that holds its name or description ([subagents][cc-sub]). `factory/src/Workshop/Costs/CostCli.cs` already
  reads `description` from those files. A script could map `agent_id` to issue and role. **Unverified:** nobody has run
  this join. The docs also say a span's `agent_id` may carry an extra label.

### What the Workshop's scripts get from a Claude Code session

- Claude Code does **not** pass `OTEL_*` variables to the commands it runs. A script needs its own endpoint setting.
- With tracing on, Bash commands do inherit `TRACEPARENT`. A script that read it could put its spans under the tool call
  that started it. **Unverified:** the .NET SDK does not do this by itself for a console program, as far as we know, so
  expect a few lines of code.

## What Aspire offers

### Standalone dashboard, no AppHost

`aspire dashboard run` starts a dashboard with OTLP/gRPC on 4317, OTLP/HTTP on 4318 and the UI on 18888, protected by a
browser token ([standalone dashboard][asp-standalone], [command reference][asp-run]). `aspire otel logs|traces|spans`
reads it from the terminal and `aspire export` saves a zip ([export][asp-export]). A container image also exists. Names
of telemetry services are not "resources" there: no process health, console capture or restart controls.

### Does telemetry survive a restart?

**Yes, if asked to. No, by default.** The standalone dashboard defaults to a temporary database that is deleted at
shutdown. Since [Aspire 13.6][asp-136] it stores data in SQLite and has three modes ([data persistence][asp-persist]):

| Mode | Behaviour |
| --- | --- |
| `None` (standalone default) | Gone when the dashboard stops |
| `Run` (AppHost default) | One database per start; keeps 10 unpinned runs, pruning the oldest |
| `Resume` | One database reused across restarts; one writer at a time |

```bash
aspire dashboard run --application-name workshop --persistence Resume
```

**It still is not a history store for flow work.** Its docs say it is for development and short-term diagnostics, with no
backups, encryption or disk quota. Old data is evicted at the limits: 100,000 logs, 100,000 traces and 50,000 metric
points per dimension by default ([configuration][asp-config]). A new dashboard version may be unable to open runs saved
by an older one. We found no built-in way to ask "median build time per week" or to join data with job files.

For real history across weeks, use one of these:

- **The job files** (simplest). They are already structured and sit beside the work.
- **An OpenTelemetry Collector writing files** ([file exporter][otel-file], alpha), then scripts over the files.
- **A metrics, log or trace backend** such as Prometheus with Grafana. Prometheus keeps only 15 days unless told
  otherwise ([Prometheus storage][prom]), and holds metrics, not traces.

### AppHost for the Workshop, or none

None. An AppHost starts and watches resources. The thing we most want to watch is the Claude Code session that a person
starts in a terminal, which an AppHost would not own. The scripts run for seconds and exit. A second AppHost would add a
project to `factory/` and compete with `aspire.config.json`, which points at the app's `src/AppHost`. Aspire can host
console apps and executables if that changes ([console apps][asp-console], [executables][asp-exe]).

## What the Workshop already records

Each job has a folder in `factory/jobs/<issue>/`.

| File | Holds | Kept per round? |
| --- | --- | --- |
| `job.json` | Stage, round count, every move with time and optional note | Yes, appended |
| `intake.json`, `route.json` | Decision, risk, kind, surfaces, reviewers and models | Written once in a normal job |
| `spec.md`, `build.md` | The spec; the builder's notes | `build.md` often has a section per round |
| `gate.json`, `gate.log` | Pass or fail, failure codes, time; full check output with test durations | **No, last run only** |
| `review-<reviewer>.json`, `approval.json` | Verdict and findings; the approver's decision | **No, last round only** |
| `cost.json` | Per agent run: role, round, tokens, cost | Rebuilt from transcripts each time |

Two limits on that last row. Claude Code deletes transcripts after 30 days by default ([subagents][cc-sub]), so a late
`cost.cs` run can find nothing. And the transcript format is internal and can change between releases
([sessions][cc-sessions]), which `cost.cs` depends on. Telemetry is the supported interface.

### Questions the files can already answer

- How long each stage takes, and how long a job takes from first move to merge.
- How many build rounds jobs need, and which stage sent them back.
- How often jobs reach a person, and why (from the move notes).
- Cost per job, per role and per round (agents only).
- Intake's accept, reject and needs-info rates; risk and kind mix.
- Which reviewers found what in a job's **last** round, and which follow-ups the approver filed.

### Questions that need something new

| Question | Needs telemetry? |
| --- | --- |
| Why exactly was a job sent back in an earlier round? | No. Keep each round's gate and review files |
| Which gate check or test fails or flakes most? | No. Keep each round's `gate.json` and log |
| How long does intake take on a new job? | No. `job.json` records no start time; add one |
| Which `checks.sh` step is slow? | No. Record step timings |
| How long was each agent run? | No. Transcripts have timestamps. `subagent_completed` also gives it |
| Which tools fail or retry inside a run; permission waits; API errors | **Yes** (or parse transcripts) |
| Where does one slow build spend its time? | **Yes**, traces show it best |
| What does the orchestrator itself cost? | **Yes** for a session total. Splitting it by job stays unsolved |
| Did a merged change cause a later bug? | Neither. That needs issue and pull request history |

## Baseline from the existing job folders

Computed on 2026-12-08 from 77 jobs, whose moves span 38 hours (2026-12-07 04:37 to 2026-12-08 18:41 UTC). This is a
small, young sample. Many jobs were small test and comment fixes (27 of the 69 accepted were low-risk `test-fix` jobs).

**Outcomes.** 69 merged and 8 rejected. 4 moves to needs-info.

**Lead time** (first recorded move to merge, merged jobs): median 14.6 minutes, 90th percentile 37.8, longest 69.8.

**Time per visit to a stage**, in minutes:

| Stage | Visits | Median | 90th percentile | Total |
| --- | --- | --- | --- | --- |
| Spec | 69 | 0.9 | 2.6 | 152 |
| Build | 87 | 2.7 | 7.5 | 384 |
| Gate | 85 | 0.8 | 2.0 | 132 |
| Review | 82 | 0.8 | 1.9 | 87 |
| Approve (includes merge gate and CI) | 87 | 3.8 | 11.1 | 391 |
| Escalated (waiting on a person) | 21 | 2.7 | 12.9 | 107 |

A stage's time includes any wait for the orchestrator, such as the one-merge-at-a-time rule.

For merged jobs, Approve splits using `gate.json`'s time: a median 1.8 minutes up to the end of the merge gate, then 2.2
minutes to merged (mostly CI). The existing files answer this without telemetry.

**Sent back.** 14 of 69 built jobs (20%) needed more than one build round. There were 18 returns to Build:

| Reason | Returns |
| --- | --- |
| Review findings | 8 |
| A person's feedback after escalation | 5 |
| Conflicts with `main` | 3 |
| Gate failed | 2 |

Only 1 saved review file still says `changes`, so the findings behind most of the 8 review returns are no longer in the
job folders. No saved `gate.json` holds a failure. This is the clearest gap found.

**Escalations.** 21, in 18 jobs. 13 were by design (the change touched sign-in, sessions or Admin access, so a person
decides). The other 8 were friction: a blocked builder, a design choice, used-up rounds, a flaky test, or a missing
review.

**Cost** (73 jobs with a `cost.json`, agents only; amounts are left out of this note). The costliest job was about seven
times the median job.

| Role | Runs | Share of cost | Cost per run, builder = 100 |
| --- | --- | --- | --- |
| builder | 88 | 37% | 100 |
| spec-writer | 75 | 20% | 64 |
| intake | 85 | 17% | 47 |
| approver | 69 | 9% | 31 |
| security reviewer | 36 | 7% | 47 |
| code reviewer | 83 | 6% | 18 |
| UX reviewer | 18 | 3% | 42 |
| UI reviewer | 14 | under 0.1% | 2 |

Against merged jobs with one round (55 jobs), the median job with two rounds (11 jobs) cost 3.2 times as much, and with
three (2 jobs) 4.1 times. Rework is where the money and time go.

## Existing examples

### First-party

| Example | What it shows |
| --- | --- |
| [Aspire standalone dashboard sample][asp-sample] | A **C# file-based app** exporting logs, traces and metrics over OTLP to a standalone dashboard |
| [.NET: OTLP and the Aspire dashboard][ms-otlp] | Instrumenting a .NET app (a web API) |
| [Aspire console apps][asp-console], [executables][asp-exe] | Non-web processes under an AppHost |
| [Aspire dashboard and AI coding agents][asp-agents] | Agents **reading** a dashboard through the CLI or MCP, not sending to it |
| [Claude Code monitoring][cc-mon] | Enabling export and what it sends |
| [claude-code-monitoring-guide][cc-guide] | Collector and Prometheus setup. In Anthropic's GitHub organisation, signed by one author |

We found no first-party guide that sends Claude Code telemetry to the Aspire dashboard.

### Community (not authoritative)

| Example | Note |
| --- | --- |
| [N. Nikiforov, Claude Code and the Aspire dashboard][c-nik] (2025) | Same idea. It turns prompt logging **on**; don't copy that |
| [B. Wullems, Claude Code usage in the Aspire dashboard][c-wul] (2026) | Metrics, events and beta traces into a standalone dashboard |
| [NikiforovAll/ccdashboard][c-ccd] | A ready-made setup with an Aspire option. Not tried or reviewed |

We found no example of instrumenting an agent-driven build process like the Workshop end to end.

### A small check run for this note

On this machine, with Aspire CLI 17.0.1 and OpenTelemetry 1.21.0, a throwaway file-based app outside the repository sent
spans to a standalone dashboard on loopback ports:

- Export over OTLP/gRPC worked with reflection-based JSON off.
- A span from a run that disposed its tracer provider arrived. A span from a run that exited without disposing was lost.
- With `--persistence Resume`, the span was still there after a dashboard restart.
- Without `--allow-anonymous`, reading needed the login token, but the OTLP endpoint still accepted data with no key.
  Any local process can write to it ([security considerations][asp-sec] covers securing that endpoint).
- With nothing listening, disposing took about 30 ms. An endpoint that hangs instead of refusing was not tested.

Claude Code's export was **not** tested.

## Constraints and risks

### Workshop rules

- `factory/**` and `.claude/**` are protected paths (`factory/config.json`). A person builds this by hand, in issues
  labelled `manual-run` and without `workshop`.
- `factory/` never references `src/`, so the scripts cannot reuse `src/ServiceDefaults`. They need their own setup.
- File-based apps have reflection-based JSON off. New record types for job files go in
  `factory/src/Workshop/WorkshopJson.cs`.
- The scripts are short-lived. They must flush and dispose the providers on every exit path, including refusals. A
  telemetry failure must never fail a job.
- The OpenTelemetry packages are already pinned in `Directory.Packages.props`. Adding them to the Workshop changes its
  lock file.

### Secrets and personal data

- Keep these off: `OTEL_LOG_USER_PROMPTS`, `OTEL_LOG_ASSISTANT_RESPONSES`, `OTEL_LOG_TOOL_DETAILS`,
  `OTEL_LOG_TOOL_CONTENT`, `OTEL_LOG_RAW_API_BODIES`, `OTEL_RESOURCE_INCLUDE_HOST`, and detailed beta tracing
  (`ENABLE_BETA_TRACING_DETAILED`, `BETA_TRACING_ENDPOINT`). The content flags can carry prompts, commands, file
  contents and command output, so a secret could land in the store.
- **Identity is sent anyway.** `user.email` is included whenever you are signed in with OAuth, with no switch to remove
  it. `organization.id` and an anonymous `user.id` are sent too. `OTEL_METRICS_INCLUDE_ACCOUNT_UUID=false` drops the
  account IDs only. Removing the email needs a collector that filters it. We found no filter in the dashboard.
- With persistence on, that data stays on disk, unencrypted ([security considerations][asp-sec]). Keep the data
  directory outside the repository and readable only by you.
- Bind every endpoint to loopback. Keep the browser token; don't use `--allow-anonymous`.
- Don't give Workshop agents a way to read the telemetry. Intake and the reviewers handle untrusted text.
- The dashboard sends usage data to Microsoft unless `ASPIRE_DASHBOARD_TELEMETRY_OPTOUT=true`
  ([configuration][asp-config]).
- Our own script spans should carry only codes, stage names, issue numbers and durations. Never command output.

### Cloud sessions

A cloud session starts from a fresh clone on its own virtual machine, which can later be reclaimed
([cloud environments][cc-cloud]). A loopback dashboard there is out of your browser's easy reach and is lost with the
machine. Sending to a collector elsewhere breaks the loopback rule and needs an allowed domain, and environment variables
are readable by anyone who uses the environment. So leave telemetry off in cloud sessions for now. `factory/jobs/` is
git-ignored, so cloud runs also lose their job history unless it is copied out. That is true today.

## Options

| Option | What | Size | Gains | Costs |
| --- | --- | --- | --- | --- |
| **A. Keep more in job files** | Keep each round's gate, review and approval files; record job start, `checks.sh` step times and agent run times; print the baseline figures | Small: one or two `manual-run` issues | Answers most quality and flow questions, with history | No view inside a run |
| **B. Claude Code telemetry to a standalone dashboard** | A launch script with safe settings and a dashboard started with `Resume` | Very small: no C# | Traces, tool failures, durations inside runs | Roles show as `custom`; short-term only; email stored on disk |
| **C. Full instrumentation** | B, plus spans and metrics from every script, `TRACEPARENT` linking and a collector with a durable backend | Medium to large: several issues, services to run | One joined trace per job, long history | Much upkeep for one maintainer's tool |

**Recommended: A, then try B.** A gives history, which flow work needs and Aspire does not provide. B is cheap and
shows whether seeing inside runs changes any decision. Choose C only if B proves useful and the job files fall short.

Possible first changes for A, each to be designed separately:

1. Write gate, review and approval files with the round in the name, or append each result to one log per job.
2. Record the job's start time in `job.json`.
3. Add a command, or a dashboard section in `dashboard.cs`, for stage times, return reasons and cost by role.

## Smallest experiment for B

No repository change. About an hour.

1. Start the dashboard with an owner-only data directory:

   ```bash
   ASPIRE_DASHBOARD_TELEMETRY_OPTOUT=true aspire dashboard run --application-name workshop --persistence Resume
   ```

2. In another terminal, start Claude Code with:

   ```bash
   CLAUDE_CODE_ENABLE_TELEMETRY=1 CLAUDE_CODE_ENHANCED_TELEMETRY_BETA=1 \
   OTEL_METRICS_EXPORTER=otlp OTEL_LOGS_EXPORTER=otlp OTEL_TRACES_EXPORTER=otlp \
   OTEL_EXPORTER_OTLP_PROTOCOL=grpc OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317 \
   OTEL_METRICS_INCLUDE_ACCOUNT_UUID=false \
   OTEL_LOG_USER_PROMPTS=0 OTEL_LOG_ASSISTANT_RESPONSES=0 OTEL_LOG_TOOL_DETAILS=0 OTEL_LOG_TOOL_CONTENT=0 \
   claude
   ```

   Check first that `OTEL_LOG_RAW_API_BODIES` and the detailed beta tracing variables are unset.

3. Run `/workshop run` with one low-risk issue queued.
4. Check:
   - Can each subagent run be matched to `#<issue> <role>` through `agent_id`?
   - Does the trace view make a slow run easier to understand than the transcript does?
   - Do the metrics show? Claude Code sends delta temporality by default; try `cumulative` if they look wrong.
   - Is there any prompt, command or secret in the stored data?
5. Success means: you learned something about the run that the job files could not tell you. Otherwise stop at A.
6. Delete the dashboard's data afterwards.

## Open questions

1. Which decisions should the data change? For example: model per role, round limit, intake's scoping, or slow checks.
2. Is a few weeks of history enough, or must it last months?
3. Is it acceptable to store your email address in a local telemetry database?
4. Do cloud runs matter enough to need their history?
5. Should job history be kept somewhere that survives a lost checkout?

## Not verified

- Claude Code's export end to end, including the `agent_id` join and how background subagents' spans nest.
- Whether `query_source` on events shows a project agent's real name. Trace attributes replace it with `agent.custom`.
- How the Aspire dashboard displays Claude Code's metrics.
- Reading `TRACEPARENT` in the scripts.
- Export from a script on an endpoint that hangs, and OTLP logs and metrics from a file-based app (only traces were
  tried here; the first-party sample covers all three).

[cc-mon]: https://code.claude.com/docs/en/monitoring-usage
[cc-settings]: https://code.claude.com/docs/en/settings-reference#variables-claude-code-ignores-in-env
[cc-sub]: https://code.claude.com/docs/en/sub-agents
[cc-sessions]: https://code.claude.com/docs/en/sessions#where-transcripts-are-stored
[cc-cloud]: https://code.claude.com/docs/en/cloud-environments
[cc-guide]: https://github.com/anthropics/claude-code-monitoring-guide
[asp-standalone]: https://aspire.dev/dashboard/standalone/
[asp-run]: https://aspire.dev/reference/cli/commands/aspire-dashboard-run/
[asp-export]: https://aspire.dev/reference/cli/commands/aspire-export/
[asp-persist]: https://aspire.dev/dashboard/data-persistence/
[asp-config]: https://aspire.dev/dashboard/configuration/
[asp-sec]: https://aspire.dev/dashboard/security-considerations/
[asp-136]: https://devblogs.microsoft.com/aspire/whats-new-aspire-13-6/
[asp-console]: https://aspire.dev/app-host/console-apps/
[asp-exe]: https://aspire.dev/app-host/executable-resources/
[asp-agents]: https://aspire.dev/dashboard/ai-coding-agents/
[asp-sample]: https://github.com/microsoft/aspire-samples/tree/main/samples/standalone-dashboard
[ms-otlp]: https://learn.microsoft.com/en-us/dotnet/core/diagnostics/observability-otlp-example
[otel-file]: https://github.com/open-telemetry/opentelemetry-collector-contrib/tree/main/exporter/fileexporter
[prom]: https://github.com/prometheus/prometheus/blob/main/docs/storage.md
[c-nik]: https://nikiforovall.blog/productivity/2025/06/14/claude-code-telemetry-aspire.html
[c-wul]: https://bartwullems.blogspot.com/2026/09/monitoring-claude-code-usage-with.html
[c-ccd]: https://github.com/NikiforovAll/ccdashboard
