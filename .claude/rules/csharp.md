---
paths:
  - "**/*.cs"
  - "**/*.razor"
  - "**/*.csproj"
  - "**/*.props"
  - "**/*.slnx"
---

# C# and .NET

`.editorconfig` is the source of truth for formatting and naming. Where it and this file disagree, `.editorconfig` wins.

## Style

- Tabs (display width 2) in C#, `.csproj`, Razor, HTML, CSS, JS/TS, JSON and XML. Allman braces, and braces on every
  block, even a single statement.
- Every `.cs` file starts with the file header from its project folder's `file_header_template` in `.editorconfig`
  (project name included), then a blank line. `dotnet format style --diagnostics IDE0073` writes it, and the build
  fails on a missing or changed one. A new project gets its own `[<folder>/**.cs]` section; `Architecture.Tests`
  fails until it has one. The file-based apps in `factory/bin/` and `.github/scripts/`, and `.razor` files, have none.
- `using` directives outside the namespace, `System.*` first, a blank line between groups. File-scoped namespaces;
  a block-scoped one fails the build (IDE0161).
- Write explicit types, not `var`. Use keyword types (`int`, `string`). Don't qualify members with `this.`.
- Put an accessibility modifier on every non-interface member.
- Expression bodies for properties, accessors, indexers and lambdas; block bodies for methods, constructors, operators
  and local functions.
- Naming: PascalCase for types, members, constants and `static readonly` fields; `_camelCase` for private instance
  fields; `s_camelCase` for private static fields that aren't `readonly`; camelCase for locals and parameters.
- Every public and protected type and member outside test projects gets an XML doc comment; the build fails without
  one (CS1591), or when its `<param>` or `cref` doesn't match. Comments explain why, not what.

## Language

- Target .NET 11 and C# 15. `global.json` pins the SDK; where docs and repository configuration disagree, the
  configuration wins.
- Use current features where they read better: primary constructors, collection expressions, records for immutable data,
  `required` members, pattern matching and switch expressions.
- Keep nullable reference types on. A `!` needs a comment saying why the value can't be null.
- `async`/`await` all the way down: no `.Result`, `.Wait()` or `GetAwaiter().GetResult()`, and no `async void` outside
  event handlers. Async methods end in `Async` and take a `CancellationToken` when the work can be cancelled.
- No `Thread.Sleep` in production code.
- Get dependencies by constructor injection (`[Inject]` in components). Don't `new` up services or use a service locator.

## Errors, validation and logging

- Handlers return `Result` or `Result<T>` from `src/Domain` for expected failures (validation, not found, forbidden).
  Each error carries a stable code such as `"User.NotFound"` and a readable message. Callers check the `Result` before
  using its value.
- Throw only for unexpected failures (bugs, outages, broken invariants), and let them reach the global error handler or
  an `<ErrorBoundary>`.
- No empty `catch`. Catch specific exception types; catch `Exception` only at a top-level boundary.
- Validate each request with one FluentValidation `AbstractValidator<T>` in the feature's folder, registered in DI. The
  handler validates again and returns failures as a failed `Result`. No DataAnnotations for request validation.
- Log through `ILogger<T>` with message templates (`"Loaded {Count} Users"`), never string interpolation.
- Bind settings with `AddOptions<T>().BindConfiguration("Section").ValidateDataAnnotations().ValidateOnStart()`, and
  inject `IOptions<T>` rather than `IConfiguration` into feature code.

## Packages

- Central Package Management: every version lives in `Directory.Packages.props`, and a `<PackageReference>` has no
  `Version` (restore fails with NU1008). No `VersionOverride`. Keep entries alphabetical.
- Shared build settings (`TargetFramework`, `Nullable`, `TreatWarningsAsErrors`, analyzers) go in
  `Directory.Build.props`, not in project files.
- Keep new packages to a minimum and give the reason for each in the PR description.
