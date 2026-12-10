// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersPageRoleChangeTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using System.Security.Claims;

using AngleSharp.Dom;

using Domain.Abstractions;
using Domain.Constants;

using FluentValidation;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

using UI.Components.Features.Users;
using UI.InMemory;

namespace UI.Tests.Unit.Components.Features.Users;

/// <summary>
///   Assigning and removing Roles from the Users page, as a signed-in Admin, with the real handlers and validators over
///   an in-memory Tenant, or a substitute Management API where the Tenant can't stand in.
/// </summary>
public class UsersPageRoleChangeTests : BunitContext
{
	private const string BoundaryText = "auth0-own-error-text-8c2e";

	private const string RoleChangedListNotRefreshedMessage =
		"The Role was changed, but the list couldn't be refreshed. Reload the page later to see the change.";

	private static readonly UserSummary s_admin = new("auth0|admin", "Ada Admin", "ada@example.com");
	private static readonly UserSummary s_grace = new("auth0|grace", "Grace Hopper", "grace@example.com");
	private static readonly UserSummary s_noName = new("auth0|noname", null, "noname@example.com");
	private static readonly UserSummary s_bare = new("auth0|bare", null, null);

	private static readonly RoleSummary s_adminRole = new("rol_admin", ApplicationConstants.AdminRole);
	private static readonly RoleSummary s_auditor = new("rol_auditor", "Auditor");
	private static readonly RoleSummary s_editor = new("rol_editor", "Editor");
	private static readonly RoleSummary s_viewer = new("rol_viewer", "Viewer");

	// The one seed both stand-ins for the Tenant share: its Users and Roles in list order, and who holds which Role.
	// It follows the fields it reads, since static initializers run in textual order.
	private static readonly UserSummary[] SeedUsers = [s_admin, s_grace, s_noName, s_bare];
	private static readonly RoleSummary[] SeedRoles = [s_viewer, s_adminRole, s_editor, s_auditor];

	private static readonly Membership[] SeedMemberships =
	[
		new(s_adminRole.Id, s_admin.Id), new(s_adminRole.Id, s_grace.Id), new(s_editor.Id, s_admin.Id),
		new(s_viewer.Id, s_grace.Id),
	];

	private static readonly string[] StripeClassNames = ["bg-accent-50", "dark:bg-accent-950/30"];

	// The in-memory Tenant, built from the seed it shares with StubbedTenant(). The signed-in Admin holds the Admin Role
	// through its memberships, which the handlers confirm.
	private readonly InMemoryTenant _tenant = SeededTenant();

	// The page's Management API: the Tenant, unless a test points it at its own stub before it renders.
	private IManagementApi _managementApi;

	public UsersPageRoleChangeTests()
	{
		_managementApi = _tenant;
		Services.AddSingleton<IManagementApi>(_ => _managementApi);
		Services.AddSingleton(TimeProvider.System);
		Services.AddSingleton<UsersAndRolesCache>();
		Services.AddScoped<GetUsersHandler>();
		Services.AddSingleton<IValidator<ChangeRoleCommand>, ChangeRoleCommandValidator>();
		Services.AddScoped<ChangeRoleHandler>();
		Services.AddSingleton(new AdminRemovals(TimeProvider.System));
		Services.AddScoped<AdminAccess>();
		AddAuthorization()
			.SetAuthorized(s_admin.Name!)
			.SetRoles(ApplicationConstants.AdminRole)
			.SetClaims(new Claim(ClaimTypes.NameIdentifier, s_admin.Id));

		// The renderer comes last: bUnit takes no more services once it's resolved.
		SetRendererInfo(new RendererInfo("Server", isInteractive: true));
	}

	public static TheoryData<string> Changes => ["assign", "remove"];

	// Whether a Role change runs, which makes every Role button aria-disabled.
	public static TheoryData<bool> AssignButtonStates => [false, true];

	// A Role change that fails, or one that works but whose reload fails.
	public static TheoryData<string> AlertOutcomes => ["change fails", "reload fails"];

	// No alert, or the alert under the third User's row, above the last User's row.
	public static TheoryData<string> StripeCases => ["no alert", "change fails", "reload fails"];

	// A User at a striped position in the list, and one at an unstriped position.
	public static TheoryData<string, bool> AlertRowUsers => new()
	{
		{ "Grace Hopper", true },
		{ "noname@example.com", false },
	};

	public static TheoryData<string> ChangeFailures =>
	[
		ManagementApiErrors.UserNotFound,
		ManagementApiErrors.RoleNotFound,
		ManagementApiErrors.RateLimited,
		ManagementApiErrors.Forbidden,
		ManagementApiErrors.Unavailable,
	];

	[Fact]
	public void Render_UsersLoaded_ShowsAssignOrRemoveButtonPerRolePerUser()
	{
		// Arrange
		// Act
		IRenderedComponent<UsersPage> cut = RenderLoaded();

		// Assert
		ButtonLabels(cut, 0).Should().Equal(
			"Remove Admin from Ada Admin", "Assign Auditor to Ada Admin", "Remove Editor from Ada Admin",
			"Assign Viewer to Ada Admin");
		ButtonLabels(cut, 1).Should().Equal(
			"Remove Admin from Grace Hopper", "Assign Auditor to Grace Hopper", "Assign Editor to Grace Hopper",
			"Remove Viewer from Grace Hopper");
		ButtonLabels(cut, 2).Should().Equal(
			"Assign Admin to noname@example.com", "Assign Auditor to noname@example.com",
			"Assign Editor to noname@example.com", "Assign Viewer to noname@example.com");
		ButtonLabels(cut, 3).Should().Equal(
			"Assign Admin to auth0|bare", "Assign Auditor to auth0|bare", "Assign Editor to auth0|bare",
			"Assign Viewer to auth0|bare");
		IElement[] graceButtons = [.. Rows(cut)[1].QuerySelectorAll("button")];
		graceButtons.Select(button => button.TextContent.Trim()).Should().Equal(
			"Remove Admin", "Assign Auditor", "Assign Editor", "Remove Viewer");
		cut.FindAll("thead th").Select(header => header.TextContent.Trim()).Should().Equal(
			"Name", "Email", "Roles", "Change Roles");
	}

	[Theory]
	[MemberData(nameof(Changes))]
	public async Task ClickRoleButton_ChangeSucceeds_ReloadsListShowingTheChange(string change)
	{
		// Arrange
		IRenderedComponent<UsersPage> cut = RenderLoaded();
		string label = change == "assign" ? "Assign Editor to Grace Hopper" : "Remove Viewer from Grace Hopper";

		// Act
		await cut.Find($"button[aria-label='{label}']").ClickAsync(new MouseEventArgs());

		// Assert
		string[] expectedBadges = change == "assign" ? ["Admin", "Editor", "Viewer"] : ["Admin"];
		cut.WaitForAssertion(() => Badges(cut, 1).Should().Equal(expectedBadges));
		AssertGraceChanged(change);
		cut.FindAll("[role='alert']").Should().BeEmpty();
	}

	[Theory]
	[MemberData(nameof(Changes))]
	public async Task ClickRoleButton_ChangeSucceedsButReloadFails_KeepsListAndShowsRoleChangedMessage(string change)
	{
		// Arrange
		IRenderedComponent<UsersPage> cut = RenderLoaded();
		_tenant.Fail(ManagementApiCall.ListUsers, ManagementApiErrors.Unavailable);
		string label = change == "assign" ? "Assign Editor to Grace Hopper" : "Remove Viewer from Grace Hopper";

		// Act
		await cut.Find($"button[aria-label='{label}']").ClickAsync(new MouseEventArgs());

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("[role='alert']").Should().ContainSingle());
		cut.Find("[role='alert']").TextContent.Trim().Should().Be(RoleChangedListNotRefreshedMessage);
		UserRows(cut).Should().HaveCount(4);
		cut.Markup.Should().NotContain(ManagementApiErrors.UnavailableMessage);
		AssertGraceChanged(change);
	}

	[Fact]
	public async Task ClickRoleButton_AfterReloadFailedThenChangeAndReloadSucceed_ClearsRoleChangedMessage()
	{
		// Arrange
		IRenderedComponent<UsersPage> cut = RenderLoaded();
		_tenant.FailOnce(ManagementApiCall.ListUsers, ManagementApiErrors.Unavailable);
		await cut.Find("button[aria-label='Assign Editor to Grace Hopper']").ClickAsync(new MouseEventArgs());
		cut.WaitForAssertion(() => cut.Find("[role='alert']").TextContent.Should()
			.Contain(RoleChangedListNotRefreshedMessage));

		// Act
		await cut.Find("button[aria-label='Assign Auditor to Grace Hopper']").ClickAsync(new MouseEventArgs());

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("[role='alert']").Should().BeEmpty());
		cut.FindAll("tbody tr").Should().HaveCount(4);
		_tenant.Memberships.Should().Contain([
			new Membership(s_editor.Id, s_grace.Id), new Membership(s_auditor.Id, s_grace.Id),
		]);
	}

	[Fact]
	public void Render_SignedInAdmin_DisablesOnlyRemoveOwnAdminRoleButton()
	{
		// Arrange
		// Act
		IRenderedComponent<UsersPage> cut = RenderLoaded();

		// Assert
		IElement[] buttons = [.. cut.FindAll("tbody button")];
		buttons.Where(button => button.HasAttribute("aria-disabled"))
			.Select(button => button.GetAttribute("aria-label"))
			.Should().Equal("Remove Admin from Ada Admin");
		cut.Find("button[aria-label='Remove Admin from Ada Admin']").GetAttribute("aria-disabled").Should().Be("true");
		buttons.Should().NotContain(button => button.HasAttribute("disabled"));
		cut.Find("button[aria-label='Remove Admin from Grace Hopper']").HasAttribute("aria-disabled").Should().BeFalse();
		cut.Find("button[aria-label='Remove Editor from Ada Admin']").HasAttribute("aria-disabled").Should().BeFalse();
	}

	[Fact]
	public void Render_DisabledRemoveButton_HasPaleFillSlateTextAtFullOpacityInLightTheme()
	{
		// Arrange
		// Act
		IRenderedComponent<UsersPage> cut = RenderLoaded();

		// Assert
		IElement button = cut.Find("button[aria-label='Remove Admin from Ada Admin']");
		button.GetAttribute("aria-disabled").Should().Be("true");
		button.HasAttribute("disabled").Should().BeFalse();
		string[] classes = Classes(button);
		classes.Should().Contain([
			"aria-disabled:cursor-not-allowed", "aria-disabled:bg-accent-100", "aria-disabled:text-slate-700",
			"aria-disabled:hover:bg-accent-100",
		])
			.And.NotContain("aria-disabled:opacity-50")
			.And.NotContain(cssClass => cssClass.StartsWith("disabled:", StringComparison.Ordinal));
	}

	[Fact]
	public void Render_DisabledRemoveButton_KeepsDimmedDarkFillInDarkTheme()
	{
		// Arrange
		// Act
		IRenderedComponent<UsersPage> cut = RenderLoaded();

		// Assert
		IElement button = cut.Find("button[aria-label='Remove Admin from Ada Admin']");
		button.GetAttribute("aria-disabled").Should().Be("true");
		button.HasAttribute("disabled").Should().BeFalse();
		Classes(button).Should().Contain([
			"dark:bg-accent-700", "dark:hover:bg-accent-600", "dark:aria-disabled:bg-accent-700",
			"dark:aria-disabled:text-white", "dark:aria-disabled:hover:bg-accent-600", "dark:aria-disabled:opacity-50",
		])
			.And.NotContain(cssClass => cssClass.StartsWith("dark:disabled:", StringComparison.Ordinal));
	}

	[Theory]
	[MemberData(nameof(AssignButtonStates))]
	public void Render_AssignButton_KeepsOutlineClassesWithDimmedDisabledState(bool changeRuns)
	{
		// Arrange
		_managementApi = StubbedTenant();
		TaskCompletionSource<Result> pending = new();
		_managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(pending.Task);
		IRenderedComponent<UsersPage> cut = RenderLoaded();

		// Act
		if (changeRuns)
		{
			cut.Find("button[aria-label='Assign Editor to Grace Hopper']").Click();
		}

		// Assert
		cut.WaitForAssertion(() => cut.Find("button[aria-label='Assign Auditor to Grace Hopper']")
			.GetAttribute("aria-disabled").Should().Be(changeRuns ? "true" : null));
		IElement button = cut.Find("button[aria-label='Assign Auditor to Grace Hopper']");
		button.HasAttribute("disabled").Should().BeFalse();
		string[] classes = Classes(button);
		classes.Should().Contain([
			"aria-disabled:opacity-50", "border-accent-300", "text-slate-800", "hover:bg-accent-200",
			"dark:border-accent-700", "dark:text-slate-100", "dark:hover:bg-accent-800",
		]);
		classes.Should().NotContain([
			"aria-disabled:bg-accent-100", "aria-disabled:text-slate-700", "aria-disabled:hover:bg-accent-100",
		])
			.And.NotContain(cssClass => cssClass.StartsWith("dark:aria-disabled:", StringComparison.Ordinal)
				&& cssClass != "dark:aria-disabled:hover:bg-transparent")
			.And.NotContain(cssClass => cssClass.StartsWith("disabled:", StringComparison.Ordinal));
		pending.SetResult(Result.Ok());
	}

	[Fact]
	public void Render_DisabledAssignButton_KeepsUnfilledBackgroundOnHoverInBothThemes()
	{
		// Arrange
		_managementApi = StubbedTenant();
		TaskCompletionSource<Result> pending = new();
		_managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(pending.Task);
		IRenderedComponent<UsersPage> cut = RenderLoaded();

		// Act
		cut.Find("button[aria-label='Assign Editor to Grace Hopper']").Click();

		// Assert
		cut.WaitForAssertion(() => cut.Find("button[aria-label='Assign Auditor to Grace Hopper']")
			.GetAttribute("aria-disabled").Should().Be("true"));
		IElement button = cut.Find("button[aria-label='Assign Auditor to Grace Hopper']");
		Classes(button).Should().Contain([
			"hover:bg-accent-200", "dark:hover:bg-accent-800", "aria-disabled:hover:bg-transparent",
			"dark:aria-disabled:hover:bg-transparent",
		]);
		pending.SetResult(Result.Ok());
	}

	[Theory]
	[MemberData(nameof(ChangeFailures))]
	public void ClickRoleButton_ChangeFails_ShowsCodeAndFixedMessageAndKeepsList(string code)
	{
		// Arrange
		_managementApi = StubbedTenant();
		_managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Fail(code, BoundaryText));
		IRenderedComponent<UsersPage> cut = RenderLoaded();

		// Act
		cut.Find("button[aria-label='Assign Editor to Grace Hopper']").Click();

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("[role='alert']").Should().ContainSingle());
		string alert = cut.Find("[role='alert']").TextContent;
		alert.Should().Contain(code).And.Contain(FixedMessageFor(code));
		UserRows(cut).Should().HaveCount(4);
		cut.Markup.Should().NotContain(BoundaryText);
	}

	[Fact]
	public async Task ClickRoleButton_RemoveLastAdminRoleMember_ShowsLastAdminRemovalMessageAndKeepsList()
	{
		// Arrange
		_managementApi = StubbedTenant();
		// The page's list shows Grace as an Admin, but by the time the handler looks, she is the Role's only member.
		SetMembersThen(s_adminRole, [s_admin, s_grace], [s_grace]);
		IRenderedComponent<UsersPage> cut = RenderLoaded();

		// Act
		await cut.Find("button[aria-label='Remove Admin from Grace Hopper']").ClickAsync(new MouseEventArgs());

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("[role='alert']").Should().ContainSingle());
		string alert = cut.Find("[role='alert']").TextContent;
		alert.Should().Contain(RoleChangeErrors.LastAdminRemoval)
			.And.Contain(RoleChangeErrors.LastAdminRemovalMessage);
		UserRows(cut).Should().HaveCount(4);
		Badges(cut, 1).Should().Equal("Admin", "Viewer");
		await _managementApi.DidNotReceive()
			.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	[Fact]
	public void ClickRoleButton_WhileChangeRuns_DisablesRoleButtons()
	{
		// Arrange
		_managementApi = StubbedTenant();
		TaskCompletionSource<Result> pending = new();
		_managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(pending.Task);
		IRenderedComponent<UsersPage> cut = RenderLoaded();

		// Act
		cut.Find("button[aria-label='Assign Editor to Grace Hopper']").Click();

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("tbody button").Should()
			.OnlyContain(button => button.GetAttribute("aria-disabled") == "true" && !button.HasAttribute("disabled")));
		pending.SetResult(Result.Ok());
		cut.WaitForAssertion(() => cut.FindAll("tbody button")
			.Where(button => button.GetAttribute("aria-label") != "Remove Admin from Ada Admin")
			.Should().OnlyContain(button => !button.HasAttribute("aria-disabled") && !button.HasAttribute("disabled")));
	}

	[Fact]
	public async Task ClickRoleButton_AriaDisabledWhileChangeRuns_StartsNoSecondChange()
	{
		// Arrange
		_managementApi = StubbedTenant();
		TaskCompletionSource<Result> pending = new();
		_managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(pending.Task);
		IRenderedComponent<UsersPage> cut = RenderLoaded();
		Task first = cut.Find("button[aria-label='Assign Editor to Grace Hopper']").ClickAsync(new MouseEventArgs());
		cut.WaitForAssertion(() => cut.Find("button[aria-label='Assign Auditor to Grace Hopper']")
			.GetAttribute("aria-disabled").Should().Be("true"));

		// Act
		await cut.Find("button[aria-label='Assign Auditor to Grace Hopper']").ClickAsync(new MouseEventArgs());

		// Assert
		await _managementApi.Received(1)
			.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
		pending.SetResult(Result.Ok());
		await first;
		cut.WaitForAssertion(() => cut.Find("button[aria-label='Assign Auditor to Grace Hopper']")
			.HasAttribute("aria-disabled").Should().BeFalse());
		await _managementApi.Received(1)
			.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task ClickRoleButton_OwnAdminRoleRemoveButton_IgnoresTheClick()
	{
		// Arrange
		IRenderedComponent<UsersPage> cut = RenderLoaded();
		int callsBefore = _tenant.Calls.Count;

		// Act
		await cut.Find("button[aria-label='Remove Admin from Ada Admin']").ClickAsync(new MouseEventArgs());

		// Assert
		_tenant.Calls.Skip(callsBefore).Should().NotContain(call =>
			call.Call == ManagementApiCall.RemoveRole || call.Call == ManagementApiCall.ListUserRoles);
		cut.FindAll("[role='alert']").Should().BeEmpty();
		_tenant.Memberships.Should().Contain(new Membership(s_adminRole.Id, s_admin.Id));
	}

	[Theory]
	[MemberData(nameof(AlertOutcomes))]
	public async Task ClickRoleButton_ChangeOrReloadFails_ShowsAlertInRowUnderClickedUser(string outcome)
	{
		// Arrange
		IRenderedComponent<UsersPage> cut = RenderLoaded();
		FailAfterLoad(outcome);

		// Act
		await cut.Find("button[aria-label='Assign Editor to noname@example.com']").ClickAsync(new MouseEventArgs());

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("[role='alert']").Should().ContainSingle());
		IElement alert = cut.Find("[role='alert']");
		alert.Closest("table").Should().NotBeNull();
		IElement? alertRow = alert.Closest("tr");
		alertRow.Should().NotBeNull();
		IElement? previous = alertRow!.PreviousElementSibling;
		previous.Should().NotBeNull();
		previous!.QuerySelector("button[aria-label='Assign Editor to noname@example.com']").Should().NotBeNull();
		IElement[] cells = [.. alertRow.Children];
		cells.Should().ContainSingle();
		cells[0].LocalName.Should().Be("td");
		cells[0].GetAttribute("colspan").Should().Be("4");
		UserRows(cut).Should().HaveCount(4);
	}

	[Theory]
	[MemberData(nameof(StripeCases))]
	public async Task Render_AlertShownOrNot_StripesUserRowsByTheirPositionInTheList(string alertCase)
	{
		// Arrange
		IRenderedComponent<UsersPage> cut = RenderLoaded();
		if (alertCase != "no alert")
		{
			FailAfterLoad(alertCase);
		}

		// Act
		if (alertCase != "no alert")
		{
			await cut.Find("button[aria-label='Assign Editor to noname@example.com']").ClickAsync(new MouseEventArgs());
			cut.WaitForAssertion(() => cut.FindAll("[role='alert']").Should().ContainSingle());
		}

		// Assert
		IElement[] rows = UserRows(cut);
		rows.Should().HaveCount(4);
		for (int index = 0; index < rows.Length; index++)
		{
			string[] expected = index % 2 == 1 ? StripeClassNames : [];
			StripeClasses(rows[index]).Should().BeEquivalentTo(expected, $"the User row at index {index}");
			Classes(rows[index]).Should().NotContain(cssClass =>
				cssClass.StartsWith("even:", StringComparison.Ordinal) ||
				cssClass.StartsWith("dark:even:", StringComparison.Ordinal));
		}
	}

	[Theory]
	[MemberData(nameof(AlertRowUsers))]
	public async Task ClickRoleButton_ChangeFails_AlertRowMatchesItsUserRowsStripe(string who, bool striped)
	{
		// Arrange
		_tenant.Fail(ManagementApiCall.AssignRole, ManagementApiErrors.Unavailable);
		IRenderedComponent<UsersPage> cut = RenderLoaded();

		// Act
		await cut.Find($"button[aria-label='Assign Editor to {who}']").ClickAsync(new MouseEventArgs());

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("[role='alert']").Should().ContainSingle());
		IElement alertRow = cut.Find("[role='alert']").Closest("tr")!; // The alert sits in a row of the table.
		IElement userRow = alertRow.PreviousElementSibling!; // The alert row always follows its User's row.
		StripeClasses(alertRow).Should().BeEquivalentTo(striped ? StripeClassNames : []);
		StripeClasses(alertRow).Should().BeEquivalentTo(StripeClasses(userRow));
	}

	[Theory]
	[MemberData(nameof(AlertOutcomes))]
	public async Task ClickRoleButton_ChangeOrReloadFails_KeepsAlertStickyWithinScrollRegionWidth(string outcome)
	{
		// Arrange
		IRenderedComponent<UsersPage> cut = RenderLoaded();
		FailAfterLoad(outcome);

		// Act
		await cut.Find("button[aria-label='Assign Editor to noname@example.com']").ClickAsync(new MouseEventArgs());

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("[role='alert']").Should().ContainSingle());
		IElement alert = cut.Find("[role='alert']");
		// bUnit wraps the elements it finds, so reference checks fail; the page has one region, and the alert is in it.
		cut.FindAll("[role='region']").Should().ContainSingle();
		IElement? region = alert.Closest("[role='region']");
		region.Should().NotBeNull();
		Classes(region!).Should().Contain("@container");
		Classes(alert).Should().Contain([
			"sticky", "left-4", "max-w-[calc(100cqw-2rem)]", "rounded-2xl", "border", "border-amber-200",
			"bg-amber-50", "text-amber-800", "dark:border-amber-500/30", "dark:bg-amber-500/10",
			"dark:text-amber-200",
		]);
	}

	[Fact]
	public async Task Dispose_WhileChangeRunsThenChangeSucceeds_StopsWithoutReloadingOrThrowing()
	{
		// Arrange
		_managementApi = StubbedTenant();
		TaskCompletionSource<Result> pending = new();
		_managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(pending.Task);
		IRenderedComponent<UsersPage> cut = RenderLoaded();
		Task click = cut.Find("button[aria-label='Assign Editor to Grace Hopper']").ClickAsync(new MouseEventArgs());

		// Act
		await DisposeComponentsAsync();
		pending.SetResult(Result.Ok());
		await click;

		// Assert
		Exception? unhandled = Renderer.UnhandledException.IsCompleted ? await Renderer.UnhandledException : null;
		unhandled.Should().BeNull();
		await _managementApi.Received(1).ListUsersAsync(Arg.Any<CancellationToken>());
	}

	private IRenderedComponent<UsersPage> RenderLoaded()
	{
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();
		cut.WaitForAssertion(() => cut.FindAll("tbody tr").Should().HaveCount(4));

		return cut;
	}

	private static IElement[] Rows(IRenderedComponent<UsersPage> cut)
	{
		return [.. cut.FindAll("tbody tr")];
	}

	// The rows that show a User, leaving out a Role-change alert row.
	private static IElement[] UserRows(IRenderedComponent<UsersPage> cut)
	{
		return [.. Rows(cut).Where(row => row.QuerySelector("button") is not null)];
	}

	private static string?[] ButtonLabels(IRenderedComponent<UsersPage> cut, int row)
	{
		return [.. Rows(cut)[row].QuerySelectorAll("button").Select(button => button.GetAttribute("aria-label"))];
	}

	private static string[] Classes(IElement button)
	{
		return [.. button.ClassList];
	}

	// A row's stripe, in Light and Dark.
	private static string[] StripeClasses(IElement row)
	{
		return [.. row.ClassList.Where(cssClass => StripeClassNames.Contains(cssClass, StringComparer.Ordinal))];
	}

	private static string[] Badges(IRenderedComponent<UsersPage> cut, int row)
	{
		return [.. Rows(cut)[row].QuerySelectorAll("td")[2].QuerySelectorAll("span")
			.Select(badge => badge.TextContent.Trim())];
	}

	private static string FixedMessageFor(string code) => code switch
	{
		ManagementApiErrors.UserNotFound => ManagementApiErrors.UserNotFoundMessage,
		ManagementApiErrors.RoleNotFound => ManagementApiErrors.RoleNotFoundMessage,
		ManagementApiErrors.Forbidden => ManagementApiErrors.ForbiddenMessage,
		ManagementApiErrors.RateLimited => ManagementApiErrors.RateLimitedMessage,
		_ => ManagementApiErrors.UnavailableMessage,
	};

	// Each seeded User, then each Role, then each membership, in the seed's order.
	private static InMemoryTenant SeededTenant()
	{
		InMemoryTenant tenant = new();
		foreach (UserSummary user in SeedUsers)
		{
			tenant.AddUser(user);
		}

		foreach (RoleSummary role in SeedRoles)
		{
			tenant.AddRole(role);
		}

		foreach (Membership membership in SeedMemberships)
		{
			tenant.AddMember(membership.RoleId, membership.UserId);
		}

		return tenant;
	}

	// A Tenant's answers from a stub, for a test the in-memory Tenant can't stand in for: built from the seed it shares
	// with _tenant, every Role change succeeding unless the test says otherwise.
	private static IManagementApi StubbedTenant()
	{
		IManagementApi managementApi = Substitute.For<IManagementApi>();
		managementApi.ListUsersAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>([.. SeedUsers]));
		managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([.. SeedRoles]));
		foreach (RoleSummary role in SeedRoles)
		{
			SetMembers(managementApi, role);
		}

		// The handlers confirm the signed-in Admin still holds the Admin Role in the Tenant.
		managementApi.ListUserRolesAsync(s_admin.Id, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([.. SeededRolesOf(s_admin)]));
		managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Ok());
		managementApi.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Ok());

		return managementApi;
	}

	// The Role's members as the seed's memberships give them, in membership order.
	private static void SetMembers(IManagementApi managementApi, RoleSummary role)
	{
		UserSummary[] members =
		[
			.. SeedMemberships.Where(membership => membership.RoleId == role.Id)
				.Select(membership => SeedUsers.Single(user => user.Id == membership.UserId)),
		];
		managementApi.ListRoleMembersAsync(role.Id, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>(members));
	}

	// The seeded Roles the seed's memberships give the User, in Role order.
	private static IEnumerable<RoleSummary> SeededRolesOf(UserSummary user)
	{
		return SeedRoles.Where(role => SeedMemberships.Contains(new Membership(role.Id, user.Id)));
	}

	private void SetMembersThen(RoleSummary role, UserSummary[] first, UserSummary[] then)
	{
		_managementApi.ListRoleMembersAsync(role.Id, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>(first), Result.Ok<IReadOnlyList<UserSummary>>(then));
	}

	// Once the page has loaded, makes the next Role change fail, or the reload after it.
	private void FailAfterLoad(string outcome)
	{
		_tenant.Fail(outcome == "change fails" ? ManagementApiCall.AssignRole : ManagementApiCall.ListUsers,
			ManagementApiErrors.Unavailable);
	}

	// Grace gained the Editor Role (assign) or lost the Viewer Role (remove) in the Tenant, and nothing else changed.
	private void AssertGraceChanged(string change)
	{
		List<Membership> expected = [.. SeedMemberships];
		if (change == "assign")
		{
			expected.Add(new Membership(s_editor.Id, s_grace.Id));
		}
		else
		{
			expected.Remove(new Membership(s_viewer.Id, s_grace.Id));
		}

		_tenant.Memberships.Should().BeEquivalentTo(expected);
	}
}
