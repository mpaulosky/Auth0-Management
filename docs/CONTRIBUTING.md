# Contributing to Auth0 Management

Thank you for taking the time to contribute. This guide covers what you need to know before you open an issue or a
pull request. If you have a suggestion for the guide itself, open a pull request to this file.

## Table of Contents

- [Code of Conduct](#code-of-conduct)
- [What this repository holds](#what-this-repository-holds)
  - [Folder structure](#folder-structure)
  - [Design decisions](#design-decisions)
- [How to contribute](#how-to-contribute)
  - [Create an issue](#create-an-issue)
  - [Work on an issue](#work-on-an-issue)
  - [Open a pull request](#open-a-pull-request)
  - [Write documentation](#write-documentation)

## Code of Conduct

We have adopted the Contributor Covenant as our [Code of Conduct](CODE_OF_CONDUCT.md), and we expect every contributor
to follow it. Please report unwanted behavior to [the project maintainer](mailto:matthew.paulosky@outlook.com).

## What this repository holds

This repository holds two things:

- **The Auth0 Management App**: a server-rendered Blazor Web App on .NET 11 and C# 14, with Tailwind CSS v4 theming
  and Auth0 authentication, that lets an Admin manage the Users and Roles of one Auth0 Tenant. See
  [CONTEXT.md](../CONTEXT.md) for its domain language.
- **The Workshop**: the software factory that builds the app, in `factory/`. It will define how work moves from an
  issue to a merged change. Until it does, the interim rules in [How to contribute](#how-to-contribute) apply, and this
  file will point to the Workshop's process once it exists.

A change to how work is done belongs in the Workshop, not in the app.

### Folder structure

This is the planned layout. `src/`, `tests/` and `factory/` are still being filled in.

```text
docs/                                   -- Documentation and guides

factory/                                -- The Workshop: the software factory that builds the app
  tests/                                -- The Workshop's own tests

src/                                    -- The app's source code
  AppHost/                              -- Aspire AppHost (local orchestration, E2E host)
  Domain/                               -- Shared Kernel: Result, Result<T>, ApplicationConstants
    Abstractions/                       -- Operation outcomes (Result, Result<T>, ResultError)
    Constants/                          -- Names the app relies on (policy, role, cookies)
  ServiceDefaults/                      -- Aspire service defaults (telemetry, health checks)
  UI/                                   -- Blazor Web App (server-rendered)
    Components/                         -- Razor components
      Features/                         -- One folder per feature (Vertical Slice Architecture)
        <Feature>/                      -- Components, requests, handler, validator for one use case
      Layout/                           -- Layout components (MainLayout, NavMenu, ReconnectModal)
      Pages/                            -- App-wide pages (Error, NotFound)
    Styles/                             -- Tailwind CSS v4 sources
    wwwroot/                            -- Static web assets (CSS, JS, etc.)

tests/                                  -- The app's test projects (<Project>.Tests.<Kind>)
  AppHost.Tests.Integration/            -- AppHost integration tests (Aspire.Hosting.Testing)
  Architecture.Tests/                   -- Architecture and slice-boundary rules
  Domain.Tests.Unit/                    -- Shared Kernel unit tests
  UI.Tests.Unit/                        -- UI component, handler and validator tests (bUnit)
  UI.Tests.Integration/                 -- UI integration tests (WebApplicationFactory)
  UI.Tests.E2E/                         -- End-to-end tests (Playwright)

Auth0Management.slnx                    -- Solution file
.editorconfig                           -- Formatting, style, and naming rules
CONTEXT.md                              -- Domain language
global.json                             -- .NET SDK version
LICENSE                                 -- License
NuGet.config                            -- Package sources
```

### Design decisions

The project maintainer makes the final call on design. These tenets guide those decisions:

1. Build the app through the Workshop.
1. Use server-rendered Blazor with Tailwind CSS v4 for the UI.
1. Use Auth0 for authentication and role-based authorization.
1. Organize code with Vertical Slice Architecture: one folder per feature, not per technical layer.
1. Return `Result`/`Result<T>` for expected failures, and validate requests with FluentValidation.
1. Use .NET Aspire for local orchestration and end-to-end test hosting.
1. Manage NuGet versions centrally in `Directory.Packages.props`.

If you have a suggestion, open an issue or raise it in your pull request.

## How to contribute

These are the interim rules, until the Workshop defines the full process.

### Create an issue

Every change starts from an issue. Create one in [the repository's issues](https://github.com/mpaulosky/Auth0-Management/issues).

- For a bug, add the `Bug` label and include the steps to reproduce it, what you expected, and what happened instead.
- For an improvement, add the `Enhancement` label and describe the change and why it helps.

Screenshots help in both cases.

### Work on an issue

1. Fork the repository, or clone it if you have write access.
1. Create a branch named for the issue: `feature/{issue}-{slug}` for new work or `fix/{issue}-{slug}` for a bug fix,
   for example `fix/42-role-list-paging`.
1. Make the change, following the formatting rules in `.editorconfig`.
1. Add tests for every behavior you add or change. We use xUnit v3, FluentAssertions, NSubstitute, bUnit and Playwright.

### Open a pull request

1. Open a pull request from your branch to `main`, and link the issue it closes.
1. A pull request without tests for its changes isn't merged.
1. CI runs two workflows on it. **Checks** (`ci.yml`) runs `factory/checks.sh --merge`, the same lints, build and tests
   as the pre-push hook plus the slow tier, and must pass before it merges. **CodeQL** (`codeql.yml`) scans the C# and
   the workflows for security flaws and reports to the Security tab; it isn't required.
1. The project maintainer reviews and merges each pull request.

### Write documentation

Documentation lives in `docs/`, linked from the main README. A new feature should come with a short description there
of what it does.

---

Thank you for helping make this project better!
