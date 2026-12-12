# What the Workshop's agents check in this repository

The Workshop's agents are the same in every repository it serves. This file holds what's specific to this one: the
agents read it, and it's this repository's to edit. Keep each section to what an agent can act on, and leave a section
empty rather than guess.

## Out of scope

The app never changes a User's password, username or identifier, never creates or deletes Users, and never deletes
Roles (`CLAUDE.md`, "Auth0 and the Management API").

## Security

- **Authorization.** Every page and endpoint that reads or changes Users or Roles requires the Admin policy with
  `[Authorize]`. `<AuthorizeView>` alone, or a hidden button, isn't a boundary.
- **Tokens and secrets.** Access, refresh and Management API tokens never reach the browser, the logs, exception
  messages or `localStorage`. No credential or Auth0 setting is committed; they come from user secrets or environment
  variables.
- **The Management API.** Calls run on the server, inside a slice's handler, behind an interface tests can substitute,
  with only the scopes `CLAUDE.md` lists. A feature that needs another scope adds it to the README's scope table.
- **Input.** User input is validated with FluentValidation, again on the server, before it reaches the Management API.
- **Errors.** Failures come back as a failed `Result` with a stable code, such as `"User.NotFound"`.
- **Escalate** any change to sign-in, the Admin policy, or the Management API's scopes or token handling.

## Browser

- The app is `preview/UI.Preview`: made-up Users and Roles, and no Auth0. Opening a page that needs sign-in signs the
  browser in as a made-up Admin, with nothing to type, and Log out makes it a Visitor again.
- To see a Role change that saves and then fails to reload the list, assign or remove a Role of Katherine Johnson.
- To see a Role change that fails, assign or remove a Role of Margaret Hamilton.
- In the screenshots, a `change-failed` state is the Users page after a Role change that failed, and a `reload-failed`
  state is the page after a Role change saved and the list failed to reload.

## Styling

The rules are `.claude/rules/blazor.md`. Above all:

- A part that stays one hue in every Palette uses a raw hue (`blue-*`) instead of `accent-*`. Text stays slate in all
  of them. The Palette menu's own panel and tiles stay slate on purpose, and fixed-meaning colours (the amber warning,
  badge tones) keep their hue.
- Every focusable element pairs `focus-visible:outline-accent-500` with `dark:focus-visible:outline-accent-300`.

## Words

User, Role, Admin, Visitor, Tenant, Theme and Palette, as `CONTEXT.md` defines them, never their _Avoid_ words.
