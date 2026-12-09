---
paths:
  - "src/**"
  - "tests/**"
---

# Architecture: Vertical Slices

Code is organized by feature, not by technical layer.

- Each feature lives in `src/UI/Components/Features/<Feature>/`: its components, request and response records, handler,
  validator and an `Add<Feature>Feature()` registration method. `Program.cs` stays a list of those calls.
- Name the folder in the plural when a type inside has the singular name (`Theme` in `Features/Themes/`): a type named
  like its own namespace doesn't compile from a sibling namespace.
- No top-level `Services/`, `Repositories/`, `Models/` or `Controllers/` folders.
- Slices don't reach into each other. Move code out of a slice only once a second slice needs it: a component to
  `Components/Shared/`, other code to a top-level `src/UI/<Concern>/` folder such as `src/UI/Security/`. Neither holds
  feature logic or depends on a slice. Duplication between slices is fine until it's truly the same concept.
- Name requests and responses after the use case (`GetUsersQuery`, `ChangeRoleCommand`), as records.
- One handler per use case, an ordinary class registered in DI. No mediator library without an ADR in `docs/adr/`.
  Two changes that differ only by a guard are one use case: assigning and removing a Role share `ChangeRoleHandler`,
  and the request names which change it is.
- `src/Domain` is the Shared Kernel and references nothing. `src/UI` references only `src/Domain` and
  `src/ServiceDefaults`.
- Put an interface at each boundary (Auth0, the Management API, cookies, HTTP, the clock) so tests can substitute it.
  Don't add an interface for a class with one implementation that isn't at a boundary.
- Use the terms in `CONTEXT.md` in code and UI text, and avoid the synonyms it lists.
