# Coding Standards

The coding standards live in `.claude/rules/`, one file per area. Claude Code loads each file only when it works on the
paths in the file's `paths:` header, and people read the same files, so there is one copy of every rule.

| File | Covers | Loads for |
| --- | --- | --- |
| [csharp.md](../.claude/rules/csharp.md) | Style, language, errors, validation, logging, packages | `*.cs`, `*.razor`, `*.csproj`, `*.props`, `*.slnx` |
| [blazor.md](../.claude/rules/blazor.md) | Components, render modes, Tailwind, Theme and Palette styling | `*.razor`, `*.razor.cs`, `*.razor.css`, `src/UI/Styles/` |
| [architecture.md](../.claude/rules/architecture.md) | Vertical slices, project references, boundaries | `src/`, `tests/` |
| [testing.md](../.claude/rules/testing.md) | Frameworks, naming, Arrange/Act/Assert, what a test proves, coverage | `tests/`, `factory/tests/` |

Rules that apply everywhere, such as Auth0 and Management API security, are in [CLAUDE.md](../CLAUDE.md).
`.editorconfig` is the source of truth for formatting and naming, and wins where a rules file disagrees with it.

To change a standard, edit its rules file. Add a new file when an area doesn't fit an existing one, and give it a
`paths:` header so it loads only where it applies.
