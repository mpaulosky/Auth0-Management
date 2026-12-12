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

## What a test proves

A test proves its criterion only if it fails when that behavior breaks. Before committing one, break the code it covers
and watch it fail. These rules come from the `dotnet-tdd` and Squad `test-discipline` skills.

- **The expected value comes from outside the code**: a literal, a worked example or the spec, never recomputed the way
  the code computes it.

  ```csharp
  // Bad: repeats the code's sum, so a wrong sum passes too
  int expected = pages.Sum(page => page.Count);
  users.Should().HaveCount(expected);
  // Good: the spec's number
  users.Should().HaveCount(150);
  ```

- **Assert the exact value**: not a substring, not a pattern something else on the page also matches, and not just
  "not null".

  ```csharp
  // Bad: any "No" in the row passes, and the page header matches the regex too
  row.TextContent.Should().Contain("No");
  Regex.IsMatch(cut.Markup, @">\s*Admin\s*</span>").Should().BeTrue();
  // Good: the one cell and the one badge; bUnit's Find fails the test when nothing matches
  cut.Find("tr[data-user-id='auth0|ada'] [data-column='required']").TextContent.Should().Be("No");
  cut.Find("[data-role-id='rol_admin']").TextContent.Trim().Should().Be("Admin");
  ```

- **A typed case picks the branch, not a string**: when a `[Theory]` case decides which assertions or setup run, take
  `TheoryData<T>` of an enum or a small record. A mistyped string silently runs the wrong branch; a mistyped case
  doesn't compile.

  ```csharp
  // Bad: "notfound" matches no branch, so that case asserts the success path and passes
  [Theory, InlineData("success"), InlineData("notfound")]
  public async Task HandleAsync_Outcome_ReturnsIt(string outcome)
  {
    if (outcome == "not-found") result.Error.Code.Should().Be("User.NotFound");
    else result.IsSuccess.Should().BeTrue();
  }
  // Good: the case is a value the compiler checks
  public enum Outcome { Success, NotFound }
  public static TheoryData<Outcome> Outcomes => new() { Outcome.Success, Outcome.NotFound };

  [Theory, MemberData(nameof(Outcomes))]
  public async Task HandleAsync_Outcome_ReturnsIt(Outcome outcome)
  {
    if (outcome == Outcome.NotFound) result.Error.Code.Should().Be("User.NotFound");
    else result.IsSuccess.Should().BeTrue();
  }
  ```

- **Verify through the public interface**: ask the way a caller would, never through private state, reflection or a
  side channel.

  ```csharp
  // Bad: reads the cache's private field
  object? entries = typeof(UsersAndRolesCache).GetField("_entries", BindingFlags.NonPublic | BindingFlags.Instance)
    ?.GetValue(cache);
  // Good
  Result<IReadOnlyList<RoleSummary>> roles =
    await tenant.ListUserRolesAsync(AdaId, TestContext.Current.CancellationToken);
  roles.Value.Should().ContainSingle(role => role.Id == ViewerRoleId);
  ```

- **Test doubles only at the system's edges**: substitute `IManagementApi` (or use `InMemoryTenant`) and `TimeProvider`.
  The app's own types (handlers, validators, caches) run for real.

  ```csharp
  // Bad: a stubbed validator can't show that a wrong rule lets a bad command through
  IValidator<ChangeRoleCommand> validator = Substitute.For<IValidator<ChangeRoleCommand>>();
  // Good: the real validator, with the Tenant faked at the edge
  ChangeRoleHandler handler = new(tenant, new ChangeRoleCommandValidator(), adminAccess, cache);
  ```

- **A fake honours every input the criterion is about**: a fake that ignores an input can't prove the code sends it.

  ```csharp
  // Bad: the whole list whatever per_page says, so asking for 50 a page passes too
  return Json(_users);
  // Good: pages by per_page, as Auth0 does, so a wrong page size shows up as missing Users
  int perPage = int.Parse(query["per_page"] ?? "50", CultureInfo.InvariantCulture);
  return Json(_users.Skip(page * perPage).Take(perPage));
  ```

- **Assert outcomes, not calls**, unless the call is the behavior: an Auth0 call made, or never made.

  ```csharp
  // Bad: proves a call happened, not that Ada now holds the Role
  await managementApi.Received(1).AssignRoleAsync(AdaId, ViewerRoleId, Arg.Any<CancellationToken>());
  // Good: what a caller sees afterwards
  result.Success.Should().BeTrue();
  (await tenant.ListUserRolesAsync(AdaId, TestContext.Current.CancellationToken)).Value
    .Should().ContainSingle(role => role.Id == ViewerRoleId);
  // Good, because here the call is the behavior: a refused change never reaches Auth0
  await managementApi.DidNotReceiveWithAnyArgs().RemoveRoleAsync(default!, default!, default);
  ```

The examples show the line that matters. A whole test still has its `// Arrange`, `// Act` and `// Assert` sections.
