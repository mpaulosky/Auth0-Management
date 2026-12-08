// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersPageRoleChangeTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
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

namespace UI.Tests.Unit.Components.Features.Users;

/// <summary>
///   Assigning and removing Roles from the Users page, as a signed-in Admin, with the real handlers and validators over
///   a substitute Management API.
/// </summary>
public class UsersPageRoleChangeTests : BunitContext
{
	private const string BoundaryText = "auth0-own-error-text-8c2e";

	private const string RoleChangedListNotRefreshedMessage =
		"The Role was changed, but the list couldn't be refreshed. Try again later.";

	private const string GenericLoadFailureMessage = "The Users couldn't be loaded. Try again later.";

	private static readonly UserSummary s_admin = new("auth0|admin", "Ada Admin", "ada@example.com");
	private static readonly UserSummary s_grace = new("auth0|grace", "Grace Hopper", "grace@example.com");
	private static readonly UserSummary s_noName = new("auth0|noname", null, "noname@example.com");
	private static readonly UserSummary s_bare = new("auth0|bare", null, null);

	private static readonly RoleSummary s_adminRole = new("rol_admin", ApplicationConstants.AdminRole);
	private static readonly RoleSummary s_auditor = new("rol_auditor", "Auditor");
	private static readonly RoleSummary s_editor = new("rol_editor", "Editor");
	private static readonly RoleSummary s_viewer = new("rol_viewer", "Viewer");

	private readonly IManagementApi _managementApi = Substitute.For<IManagementApi>();

	public UsersPageRoleChangeTests()
	{
		Services.AddSingleton(_managementApi);
		Services.AddScoped<GetUsersHandler>();
		Services.AddSingleton<IValidator<AssignRoleCommand>, AssignRoleCommandValidator>();
		Services.AddSingleton<IValidator<RemoveRoleCommand>, RemoveRoleCommandValidator>();
		Services.AddScoped<AssignRoleHandler>();
		Services.AddScoped<RemoveRoleHandler>();
		Services.AddSingleton(new AdminRemovals(TimeProvider.System));
		AddAuthorization()
			.SetAuthorized(s_admin.Name!)
			.SetRoles(ApplicationConstants.AdminRole)
			.SetClaims(new Claim(ClaimTypes.NameIdentifier, s_admin.Id));

		_managementApi.ListUsersAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>([s_admin, s_grace, s_noName, s_bare]));
		_managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([s_viewer, s_adminRole, s_editor, s_auditor]));
		SetMembers(s_adminRole, s_admin, s_grace);
		SetMembers(s_editor, s_admin);
		SetMembers(s_viewer, s_grace);
		SetMembers(s_auditor);
		// The handlers confirm the signed-in Admin still holds the Admin Role in the Tenant.
		_managementApi.ListUserRolesAsync(s_admin.Id, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([s_adminRole, s_editor]));
		_managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Ok());
		_managementApi.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Ok());

		// The renderer comes last: bUnit takes no more services once it's resolved.
		SetRendererInfo(new RendererInfo("Server", isInteractive: true));
	}

	public static TheoryData<string> Changes => ["assign", "remove"];

	// Whether a Role change runs, which disables every Role button.
	public static TheoryData<bool> AssignButtonStates => [false, true];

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
		if (change == "assign")
		{
			SetMembersThen(s_editor, [s_admin], [s_admin, s_grace]);
		}
		else
		{
			SetMembersThen(s_viewer, [s_grace], []);
		}

		IRenderedComponent<UsersPage> cut = RenderLoaded();
		string label = change == "assign" ? "Assign Editor to Grace Hopper" : "Remove Viewer from Grace Hopper";

		// Act
		await cut.Find($"button[aria-label='{label}']").ClickAsync(new MouseEventArgs());

		// Assert
		string[] expectedBadges = change == "assign" ? ["Admin", "Editor", "Viewer"] : ["Admin"];
		cut.WaitForAssertion(() => Badges(cut, 1).Should().Equal(expectedBadges));
		if (change == "assign")
		{
			await _managementApi.Received(1).AssignRoleAsync(s_grace.Id, s_editor.Id, Arg.Any<CancellationToken>());
		}
		else
		{
			await _managementApi.Received(1).RemoveRoleAsync(s_grace.Id, s_viewer.Id, Arg.Any<CancellationToken>());
		}

		await _managementApi.Received(2).ListUsersAsync(Arg.Any<CancellationToken>());
		cut.FindAll("[role='alert']").Should().BeEmpty();
	}

	[Theory]
	[MemberData(nameof(Changes))]
	public async Task ClickRoleButton_ChangeSucceedsButReloadFails_KeepsListAndShowsRoleChangedMessage(string change)
	{
		// Arrange
		SetUsersThen(UsersLoaded(), UsersFailed());
		IRenderedComponent<UsersPage> cut = RenderLoaded();
		string label = change == "assign" ? "Assign Editor to Grace Hopper" : "Remove Viewer from Grace Hopper";

		// Act
		await cut.Find($"button[aria-label='{label}']").ClickAsync(new MouseEventArgs());

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("[role='alert']").Should().ContainSingle());
		string alert = cut.Find("[role='alert']").TextContent;
		alert.Should().Contain(RoleChangedListNotRefreshedMessage)
			.And.NotContain(ManagementApiErrors.UnavailableMessage)
			.And.NotContain(GenericLoadFailureMessage);
		cut.FindAll("tbody tr").Should().HaveCount(4);
		cut.Markup.Should().NotContain(BoundaryText);
	}

	[Fact]
	public async Task ClickRoleButton_AfterReloadFailedThenChangeAndReloadSucceed_ClearsRoleChangedMessage()
	{
		// Arrange
		SetUsersThen(UsersLoaded(), UsersFailed(), UsersLoaded());
		IRenderedComponent<UsersPage> cut = RenderLoaded();
		await cut.Find("button[aria-label='Assign Editor to Grace Hopper']").ClickAsync(new MouseEventArgs());
		cut.WaitForAssertion(() => cut.Find("[role='alert']").TextContent.Should()
			.Contain(RoleChangedListNotRefreshedMessage));

		// Act
		await cut.Find("button[aria-label='Assign Auditor to Grace Hopper']").ClickAsync(new MouseEventArgs());

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("[role='alert']").Should().BeEmpty());
		cut.FindAll("tbody tr").Should().HaveCount(4);
		await _managementApi.Received(3).ListUsersAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public void Render_SignedInAdmin_DisablesOnlyRemoveOwnAdminRoleButton()
	{
		// Arrange
		// Act
		IRenderedComponent<UsersPage> cut = RenderLoaded();

		// Assert
		IElement[] buttons = [.. cut.FindAll("tbody button")];
		buttons.Where(button => button.HasAttribute("disabled"))
			.Select(button => button.GetAttribute("aria-label"))
			.Should().Equal("Remove Admin from Ada Admin");
		cut.Find("button[aria-label='Remove Admin from Grace Hopper']").HasAttribute("disabled").Should().BeFalse();
		cut.Find("button[aria-label='Remove Editor from Ada Admin']").HasAttribute("disabled").Should().BeFalse();
	}

	[Fact]
	public void Render_DisabledRemoveButton_HasPaleFillSlateTextAtFullOpacityInLightTheme()
	{
		// Arrange
		// Act
		IRenderedComponent<UsersPage> cut = RenderLoaded();

		// Assert
		IElement button = cut.Find("button[aria-label='Remove Admin from Ada Admin']");
		button.HasAttribute("disabled").Should().BeTrue();
		string[] classes = Classes(button);
		classes.Should().Contain(["disabled:bg-accent-100", "disabled:text-slate-700", "disabled:hover:bg-accent-100"])
			.And.NotContain("disabled:opacity-50");
	}

	[Fact]
	public void Render_DisabledRemoveButton_KeepsDimmedDarkFillInDarkTheme()
	{
		// Arrange
		// Act
		IRenderedComponent<UsersPage> cut = RenderLoaded();

		// Assert
		IElement button = cut.Find("button[aria-label='Remove Admin from Ada Admin']");
		button.HasAttribute("disabled").Should().BeTrue();
		Classes(button).Should().Contain([
			"dark:bg-accent-700", "dark:hover:bg-accent-600", "dark:disabled:bg-accent-700", "dark:disabled:text-white",
			"dark:disabled:hover:bg-accent-600", "dark:disabled:opacity-50",
		]);
	}

	[Theory]
	[MemberData(nameof(AssignButtonStates))]
	public void Render_AssignButton_KeepsOutlineClassesWithDimmedDisabledState(bool changeRuns)
	{
		// Arrange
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
			.HasAttribute("disabled").Should().Be(changeRuns));
		string[] classes = Classes(cut.Find("button[aria-label='Assign Auditor to Grace Hopper']"));
		classes.Should().Contain([
			"disabled:opacity-50", "border-accent-300", "text-slate-800", "hover:bg-accent-200", "dark:border-accent-700",
			"dark:text-slate-100", "dark:hover:bg-accent-800",
		]);
		classes.Should().NotContain(["disabled:bg-accent-100", "disabled:text-slate-700", "disabled:hover:bg-accent-100"])
			.And.NotContain(cssClass => cssClass.StartsWith("dark:disabled:", StringComparison.Ordinal));
		pending.SetResult(Result.Ok());
	}

	[Theory]
	[MemberData(nameof(ChangeFailures))]
	public void ClickRoleButton_ChangeFails_ShowsCodeAndFixedMessageAndKeepsList(string code)
	{
		// Arrange
		_managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Fail(code, BoundaryText));
		IRenderedComponent<UsersPage> cut = RenderLoaded();

		// Act
		cut.Find("button[aria-label='Assign Editor to Grace Hopper']").Click();

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("[role='alert']").Should().ContainSingle());
		string alert = cut.Find("[role='alert']").TextContent;
		alert.Should().Contain(code).And.Contain(FixedMessageFor(code));
		cut.FindAll("tbody tr").Should().HaveCount(4);
		cut.Markup.Should().NotContain(BoundaryText);
	}

	[Fact]
	public async Task ClickRoleButton_RemoveLastAdminRoleMember_ShowsLastAdminRemovalMessageAndKeepsList()
	{
		// Arrange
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
		cut.FindAll("tbody tr").Should().HaveCount(4);
		Badges(cut, 1).Should().Equal("Admin", "Viewer");
		await _managementApi.DidNotReceive()
			.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	[Fact]
	public void ClickRoleButton_WhileChangeRuns_DisablesRoleButtons()
	{
		// Arrange
		TaskCompletionSource<Result> pending = new();
		_managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(pending.Task);
		IRenderedComponent<UsersPage> cut = RenderLoaded();

		// Act
		cut.Find("button[aria-label='Assign Editor to Grace Hopper']").Click();

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("tbody button").Should()
			.OnlyContain(button => button.HasAttribute("disabled")));
		pending.SetResult(Result.Ok());
		cut.WaitForAssertion(() => cut.Find("button[aria-label='Assign Auditor to Grace Hopper']")
			.HasAttribute("disabled").Should().BeFalse());
	}

	[Fact]
	public async Task Dispose_WhileChangeRunsThenChangeSucceeds_StopsWithoutReloadingOrThrowing()
	{
		// Arrange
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

	private static string?[] ButtonLabels(IRenderedComponent<UsersPage> cut, int row)
	{
		return [.. Rows(cut)[row].QuerySelectorAll("button").Select(button => button.GetAttribute("aria-label"))];
	}

	private static string[] Classes(IElement button)
	{
		return [.. button.ClassList];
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

	private static Result<IReadOnlyList<UserSummary>> UsersLoaded() =>
		Result.Ok<IReadOnlyList<UserSummary>>([s_admin, s_grace, s_noName, s_bare]);

	private static Result<IReadOnlyList<UserSummary>> UsersFailed() =>
		Result.Fail<IReadOnlyList<UserSummary>>(ManagementApiErrors.Unavailable, BoundaryText);

	// ListUsersAsync answers each call with the next result in turn, repeating the last.
	private void SetUsersThen(
		Result<IReadOnlyList<UserSummary>> first, params Result<IReadOnlyList<UserSummary>>[] then)
	{
		_managementApi.ListUsersAsync(Arg.Any<CancellationToken>()).Returns(first, then);
	}

	private void SetMembers(RoleSummary role, params UserSummary[] members)
	{
		_managementApi.ListRoleMembersAsync(role.Id, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>(members));
	}

	private void SetMembersThen(RoleSummary role, UserSummary[] first, UserSummary[] then)
	{
		_managementApi.ListRoleMembersAsync(role.Id, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>(first), Result.Ok<IReadOnlyList<UserSummary>>(then));
	}
}
