---
paths:
  - "tests/**"
  - "factory/tests/**"
---

# Tests

## Frameworks

- xUnit v3 (`xunit.v3.mtp-v2`) on Microsoft.Testing.Platform, as `global.json` sets. Coverage comes from
  `Microsoft.Testing.Extensions.CodeCoverage`, not coverlet.
- FluentAssertions for every assertion, never xUnit's `Assert.*`.
- NSubstitute for test doubles, and only for interfaces.
- bUnit for components, `WebApplicationFactory<Program>` for endpoints, middleware, authorization and DI wiring, and
  Playwright (in `UI.Tests.E2E`, started through the Aspire AppHost) for end-to-end tests.

## Conventions

- Projects are named `<Project>.Tests.<Kind>` (or `Architecture.Tests`) and mirror the namespaces and `Features/` layout
  of the code they cover.
- Name tests `MethodUnderTest_Scenario_ExpectedResult`.
- Mark every test with `// Arrange`, `// Act` and `// Assert`, even when a section is empty.
- One behavior per test. Use `[Theory]` with `[InlineData]` or `[MemberData]` instead of near-identical `[Fact]`s.
- Pass `TestContext.Current.CancellationToken` to async calls. `IAsyncLifetime` returns `ValueTask` in v3.
- Write the failing test first for new behavior and bug fixes.
- Keep tests deterministic: no `Thread.Sleep`, inject `TimeProvider` instead of reading the clock, and no dependence on
  test order.
- Test through public APIs, never private state or reflection.
- Integration tests replace Auth0 and the Management API through `WithWebHostBuilder` and `ConfigureTestServices`, with a
  test authentication handler. No test calls the real Tenant.
- E2E tests read Auth0 settings and test users from configuration; never hardcode credentials.
- Test both paths of every `Result`-returning handler: the success value and each expected error code.
- Aim for at least 80% line coverage, and treat any untested new behavior as unfinished whatever the number says.
