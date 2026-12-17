# Domain Docs

How the engineering skills should consume this repo's domain documentation when exploring the codebase.

## Before exploring, read these

- **`CONTEXT.md`** at the repo root: the glossary of the app's and the Workshop's terms. `CLAUDE.md` imports it, so it
  is usually already loaded.
- **`docs/adr/`**: read ADRs that touch the area you're about to work in.

`CONTEXT.md` keeps its name, where other repositories use `GLOSSARY.md`: the Workshop seeds it and its Doctor check
requires it. When a skill says `GLOSSARY.md`, read and edit `CONTEXT.md`.

## File structure

This repository is single-context: one glossary and one ADR folder, both at the root.

```text
/
├── CONTEXT.md
├── docs/adr/
│   └── 0001-users-page-shows-only-allow-listed-messages.md
└── src/
```

## Use the glossary's vocabulary

When your output names a domain concept (in an issue title, a refactor proposal, a hypothesis, a test name), use the
term as defined in `CONTEXT.md`. Don't drift to synonyms the glossary explicitly avoids.

If the concept you need isn't in the glossary yet, that's a signal: either you're inventing language the project
doesn't use (reconsider) or there's a real gap (note it for `/domain-modeling`).

## Flag ADR conflicts

If your output contradicts an existing ADR, surface it explicitly rather than silently overriding:

> _Contradicts ADR-0001 (Users page shows only allow-listed messages), but worth reopening because…_
