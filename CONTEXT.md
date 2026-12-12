# Auth0 Management

This repository holds the Auth0 Management App, a server-rendered Blazor Web App that lets an Admin manage the Users and
Roles of one Auth0 Tenant, and the Workshop that builds it.

## Language

**Workshop**:
The software factory in `factory/` that builds the app: how work moves from an issue to a merged change, and the checks
and agents that do it. A change to how work is done goes into the Workshop, not into the app.
_Avoid_: Factory (Application_Factory, which the Workshop replaces), pipeline (the Pipeline is what a Job moves
through), template

**Tenant**:
The one Auth0 tenant the app signs people in to and manages. Every User and Role the app shows lives in it.
_Avoid_: Directory, organization, account

**Management API**:
Auth0's Management API v2, which the app calls to read and change the Tenant's Users and Roles.
The app calls it from the server with its own Machine to Machine application and a client-credentials token, separate
from the application that signs people in. The token never reaches the browser.
_Avoid_: Auth0 API, admin API

**Visitor**:
An unauthenticated caller of the app. Can see public pages, such as Home, but not the Profile page or any Admin page.
_Avoid_: Guest, anonymous user

**User**:
A person in the Tenant's user store. A Visitor becomes a User by signing in through Auth0, and can then see the Profile
page, which shows their own claims. An Admin manages the other Users of the Tenant, whether or not they ever sign in to
this app.
_Avoid_: Account, member

**Admin**:
A User whose Auth0 claims include the `Admin` Role. The only audience for the pages that manage Users and Roles.
_Avoid_: Administrator, superuser

**Role**:
An Auth0 role in the Tenant, assigned to Users to grant them permissions. `Admin` is one of them.
An Admin can assign a Role to a User, remove it from them, and create a new Role. The app doesn't delete Roles.
A removed Admin Role ends that User's access on the request that runs the app's due check, within
`AdminRevalidation:Interval`, or at once if the app has already found the removal: they are signed out of the app and
can sign in again with the Roles they have then. A newly granted Role takes effect at their next sign-in, when Auth0
issues a new ID token.
_Avoid_: Group, permission (a Role grants permissions; it isn't one)

**Profile Fields**:
The parts of a User's Auth0 profile an Admin can change: name, given name, family name, nickname, picture URL and email.
The app never changes a User's password, username or identifier, and doesn't create or delete Users.
Auth0 keeps a change only where it owns the profile: a database-connection User, or a social or enterprise User whose
profile isn't synced at each sign-in.
Distinct from the Profile page, which shows the signed-in User's own claims and changes nothing.
_Avoid_: Account details, user info

**Theme**:
The light or dark rendering mode: Light, Dark, or System (follow the OS `prefers-color-scheme`).
A Visitor or User picks it from a control in the app. It's kept in a cookie that the server reads while prerendering, so
the first paint never flashes the wrong Theme. It's System until they pick one, and picking System again returns to
following the OS.
_Avoid_: Palette, mode, color scheme

**Palette**:
The color scale that tints the app's UI: its accent (buttons, links, highlights) and its surfaces and borders, in both
Themes. Text stays neutral.
A Visitor or User picks it from a dropdown in the app's menu. The choices are Tailwind CSS hue scales such as Rose, Blue
and Violet, leaving out the gray-family scales, which look alike once tinted.
It's kept in a cookie, like the Theme, and is one fixed hue until they pick one, since the OS gives no signal to start
from. Palette decides the hue and Theme decides light or dark; neither affects the other.
_Avoid_: Theme, color scheme, skin

**Display Preference**:
A choice of how the app looks, picked by a Visitor or User: a Theme or a Palette. It's kept in a cookie the server
reads while prerendering, so the first paint already shows it, and needs no consent, since it's only about display.
_Avoid_: Setting, option

**Shared Kernel**:
The building blocks every feature needs, whatever it does or where it stores data: operation outcomes (success or
failure, with a failure category) and the names the app relies on (authorization policy, Role, cookie names).
It holds no business concepts and assumes no persistence technology.
_Avoid_: Common, Core, Utilities

**Release**:
A published, versioned snapshot of the app (`vX.Y.Z`), cut each time a change merges to `main`. A Dependabot change is
folded into the next one, and the release workflow's own blog pull requests get none.
The footer shows the Release the running build is, or the nearest Release before it.
_Avoid_: Version, build, deploy

### The Workshop

**Job**:
The Workshop's work on one issue, from Intake until it's Merged or Rejected. An issue gets one Job, ever: an issue
that comes back after its Job was Rejected is filed again as a new issue.
_Avoid_: Task, ticket, run

**Kind**:
What a Job sets out to do, which decides what it may change: a feature (new behavior), a change (to shipped behavior),
a fix (a bug in shipped code), a refactor (same behavior, cleaner code) or a test-fix (a wrong test, with no app change).
_Avoid_: Type, category

**Risk**:
How much a Job could break if it's wrong: low for a contained change with no security or data impact, medium for one
with some reach, high for one that could break much or expose data.
_Avoid_: Severity, impact

**Surface**:
A part of the app a Job touches that needs its own review: ui (pages and components a person sees) or security
(sign-in, authorization, tokens and secrets). A Job may touch neither, one or both.
_Avoid_: Area, component

**Pipeline**:
The Stages a Job moves through in order: Intake, Spec, Build, Gate, Review, Approve and Merged. A Job leaves it to wait
in NeedsInfo or Escalated, or to end in Rejected.
_Avoid_: Workflow, process; and calling the Workshop itself the Pipeline

**Stage**:
Where a Job is: one step of the Pipeline, or NeedsInfo, Rejected or Escalated.
_Avoid_: Status, state, phase

**Round**:
One attempt at a Job, by the builder or, on the manual track, by a person; each move to Build starts the next one, except a move back
for a conflict with `main`, which keeps the Round. A Job gets three Rounds, after which a failure escalates it instead
of sending it back, and each time a person sends an Escalated Job back it gets one more.
_Avoid_: Iteration, retry

**Escalated**:
The Stage of a Job that waits on a person's go-ahead or feedback. It still counts against how many Jobs run at once,
since its branch is still open.
_Avoid_: Needs-human, stuck, blocked (an issue is blocked when another open issue holds it back)

**Checks**:
The lints, build and tests every change must pass, the same on this machine and in CI: a fast tier on every push and a
slow tier before a merge. A person's push runs them too.
_Avoid_: Gate (which adds the Workshop's rules), CI checks (GitHub's check runs on a pull request)

**Gate**:
The Checks plus the Workshop's own rules for a Job (protected paths, test-first, coverage, test count and its kind), run
on the Job's commits before anything is pushed. A branch pushed by hand passes the Checks without passing the Gate.
_Avoid_: Checks, CI

**Merge Gate**:
The Gate with the Checks' slow tier, run just before a Job merges. A Job merges only once both its Merge Gate and its
pull request's CI checks pass.
_Avoid_: Final check, slow gate

**Manual track**:
How a Job a person builds goes through the Pipeline, for work only a person may do, such as a change to protected
paths. `/workshop manual <issue>` starts it and parks it at Build for the person, and `/workshop manual <issue> ready`
hands it back for the Gate, Review and Approve. Only a person's go-ahead merges it.
_Avoid_: Manual run (the label, `manual-run`, marks its issue), by hand

**Manual Gate**:
The Gate on a Job on the manual track: every rule but protected paths, whose changed files it lists for the person who
decides the merge instead of failing them.
_Avoid_: Relaxed gate, human gate
