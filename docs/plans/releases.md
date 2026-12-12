# Releases and release blog posts (#97)

**Goal:** every merged pull request gets a GitHub Release and a blog post, listed on the repository's Pages site.

**Architecture:** only the release part of the `repo-ci-baseline` Template is copied, as Blazor-Server and Articles run
it. Its workflows tag the merge commit, publish the Release and open a blog pull request that merges itself. The rest of
the Template is not applied, so the Workshop's checks and CI stay as they are.

## Decisions

- Versions start at `v0.1.0`, from this work's pull request (labelled `semver:minor`). Earlier merged pull requests get
  no Release or post.
- Each merge bumps the patch number; `semver:minor` or `semver:major` bumps more.
- Blog pull requests (`[skip-release]`) get no Release. A Dependabot pull request is folded into the next one.
- The C# scripts are used, not the Python ones. Their tests live with the Template, not here.
- Posts have no AI summary unless an `ANTHROPIC_API_KEY` secret is added.

## Approaches considered

- **Copy the release part of the Template** (chosen): proven in other repositories, with little that is new here.
- **Apply the whole Template:** would overwrite the Workshop's checks, hooks and CI.
- **Write release scripts in `factory/`:** duplicates code that is already maintained elsewhere.

## Changes from the Template

The release workflows read their secrets from a `release` environment restricted to `main`, as
[the Workshop plan](../../factory/docs/workshop.md) requires. For that, `release.yml` runs on `pull_request_target` rather than
`pull_request`, whose ref isn't `main`. It only ever checks out `main`, never a pull request's code.

## Tasks

1. **Release workflows.** `.github/workflows/release.yml`, `backfill-blog-posts.yml` and `.github/scripts/`.
2. **Site.** `docs/index.html` with `RELEASES_HTML` and `BLOGS_HTML` markers, `docs/.nojekyll`, `docs/blogs/README.md`
   and a short `README.md` with the `RELEASES` markers. Verified by generating a post locally and linting the result.
3. **CI.** A pull request that changes only release documents runs `checks.sh --docs` (the lints) under the same
   required `Checks` job. `factory/release-docs-only.sh` decides, tested in `Workshop.Tests.Repository`.
4. **Workshop.** After a merge, `/workshop` waits for the blog pull request to merge before going on.
5. **GitHub settings.** Labels `semver:minor`, `semver:major` and `docs-only`; the `release` environment; Pages from
   `main:/docs`; the Actions policy below.

## Actions policy

GitHub refuses `pull_request_target` on a public repository unless an Actions policy allows it. Without one, a merge
leaves a Release run marked `startup_failure`, with no jobs. The repository's policy
([Settings, Actions, Policies](https://github.com/mpaulosky/Auth0-Management/settings/actions/rules/25718)) is:

| Field | Value |
| ----- | ----- |
| Name | Release workflow may use pull_request_target |
| Enforcement | Active |
| Workflow path | `.github/workflows/release.yml` only |
| Allowed events | `pull_request_target`, `workflow_dispatch` |

The allowed events are the only ones that workflow can then start from, so a new trigger in `release.yml` needs adding
here too. Keep the workflow path: without it the list would apply to CI as well. Other workflows stay under GitHub's
default block.

"Allow GitHub Actions to create and approve pull requests" stays off. The blog pull request is opened with
`RELEASE_PR_PAT`, so when that token expires, renew it and run the Release workflow by hand with the number of each pull
request that was missed.

## What the owner does

Add `RELEASE_PR_PAT` to the `release` environment before merging: a fine-grained token for this repository with read and
write access to contents, pull requests and workflows. This repository doesn't let `GITHUB_TOKEN` open pull requests, so
without it no blog pull request is created.

## Proof

A merge publishes the next Release, opens a blog pull request that merges itself, and the Pages site lists both. If no
Release run starts for a merge, run the Release workflow by hand with the pull request's number. `v0.1.0` was published
that way, because the policy didn't exist yet.
