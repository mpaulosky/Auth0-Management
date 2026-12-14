// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersPageTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using System.Diagnostics.CodeAnalysis;

using AngleSharp.Dom;

using Domain.Abstractions;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

using UI.Components.Features.Users;
using UI.InMemory;

namespace UI.Tests.Unit.Components.Features.Users;

public class UsersPageTests : BunitContext
{
	private const string NotSet = "Not set";

	private readonly InMemoryTenant _tenant = new();

	// The page's Management API: the Tenant, unless a test points it at its own stub before it renders.
	private IManagementApi _managementApi;

	public UsersPageTests()
	{
		_managementApi = _tenant;
		Services.AddSingleton<IManagementApi>(_ => _managementApi);
		Services.AddUsersPage();

		// The page is static, but the UsersList inside it is interactive (InteractiveServer, not prerendered), so bUnit
		// needs to know which renderer the list stands in for. SetRendererInfo resolves the renderer, after which bUnit
		// takes no more services, so it comes last.
		SetRendererInfo(new RendererInfo("Server", isInteractive: true));
	}

	public static TheoryData<string, string> KnownFailures => new()
	{
		{ ManagementApiErrors.RateLimited, ManagementApiErrors.RateLimitedMessage },
		{ ManagementApiErrors.Forbidden, ManagementApiErrors.ForbiddenMessage },
		{ ManagementApiErrors.Unavailable, ManagementApiErrors.UnavailableMessage },
		{ ManagementApiErrors.RoleNotFound, ManagementApiErrors.RoleNotFoundMessage },
	};

	/// <summary>A column of the Users table, numbered in the order the table shows them.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum Column
	{
		Name,
		Email,
	}

	public static TheoryData<Column> NameAndEmailColumns => [Column.Name, Column.Email];

	[Fact]
	public void Render_WhileLoading_ShowsLoadingState()
	{
		// Arrange
		_managementApi = Substitute.For<IManagementApi>();
		TaskCompletionSource<Result<IReadOnlyList<UserSummary>>> pending = new();
		_managementApi.ListUsersAsync(Arg.Any<CancellationToken>()).Returns(pending.Task);

		// Act
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();

		// Assert
		cut.Markup.Should().Contain("Loading Users…");
		cut.FindAll("table").Should().BeEmpty();
	}

	[Fact]
	public async Task Dispose_WhileLoading_LeavesTheSharedLoadForTheNextVisit()
	{
		// Arrange
		_managementApi = Substitute.For<IManagementApi>();
		TaskCompletionSource<Result<IReadOnlyList<UserSummary>>> pending = new();
		CancellationToken loadToken = CancellationToken.None;
		_managementApi.ListUsersAsync(Arg.Do<CancellationToken>(token => loadToken = token)).Returns(pending.Task);
		_managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([]));
		Render<UsersPage>();

		// Act
		await DisposeComponentsAsync();
		IRenderedComponent<UsersPage> next = Render<UsersPage>();
		pending.SetResult(Result.Ok<IReadOnlyList<UserSummary>>([new UserSummary("auth0|ada", "Ada Lovelace", null)]));

		// Assert
		loadToken.CanBeCanceled.Should().BeFalse("the load is shared, so one page leaving doesn't cancel it");
		next.WaitForAssertion(() => next.Markup.Should().Contain("Ada Lovelace"));
		await _managementApi.Received(1).ListUsersAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public void Render_NoUsers_ShowsEmptyState()
	{
		// Arrange
		// The Tenant has no Users.

		// Act
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();

		// Assert
		cut.WaitForAssertion(() => cut.Markup.Should().Contain("The Tenant has no Users."));
		cut.FindAll("table").Should().BeEmpty();
		cut.Markup.Should().NotContain("Loading Users…");
	}

	[Fact]
	public void Render_UsersLoaded_ShowsOneRowPerUserWithNameEmailAndRoleBadges()
	{
		// Arrange
		UserSummary ada = new("auth0|ada", "Ada Lovelace", "ada@example.com");
		UserSummary grace = new("auth0|grace", "Grace Hopper", "grace@example.com");
		AddUsers(ada, grace);
		AddRoles(new RoleSummary("rol_viewer", "Viewer"), new RoleSummary("rol_admin", "Admin"));
		AddMembers("rol_viewer", ada, grace);
		AddMembers("rol_admin", ada);

		// Act
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("tbody tr").Should().HaveCount(2));
		IElement[] rows = [.. cut.FindAll("tbody tr")];
		AssertRow(rows[0], "Ada Lovelace", "ada@example.com", "Admin", "Viewer");
		AssertRow(rows[1], "Grace Hopper", "grace@example.com", "Viewer");
		cut.Markup.Should().NotContain("Loading Users…");
	}

	[Theory]
	[InlineData(null, "ada@example.com")]
	[InlineData("Ada Lovelace", null)]
	public void Render_UserMissingField_ShowsNotSet(string? name, string? email)
	{
		// Arrange
		AddUsers(new UserSummary("auth0|ada", name, email));

		// Act
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("tbody tr").Should().ContainSingle());
		IElement[] cells = [.. cut.Find("tbody tr").QuerySelectorAll("td")];
		cells[0].TextContent.Trim().Should().Be(name ?? NotSet);
		cells[1].TextContent.Trim().Should().Be(email ?? NotSet);
	}

	[Theory]
	[MemberData(nameof(KnownFailures))]
	public void Render_KnownFailureCode_ShowsReadableMessageForThatCode(string code, string expectedMessage)
	{
		// Arrange
		_managementApi = Substitute.For<IManagementApi>();
		_managementApi.ListUsersAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Fail<IReadOnlyList<UserSummary>>(code, "auth0-own-error-text-5d1a"));

		// Act
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();

		// Assert
		cut.WaitForAssertion(() => cut.Find("[role='alert']").TextContent.Should().Contain(expectedMessage));
		cut.FindAll("table").Should().BeEmpty();
		cut.Markup.Should().NotContain("auth0-own-error-text-5d1a");
	}

	[Fact]
	public void Render_UnknownFailureCode_ShowsGenericMessageNotFailureText()
	{
		// Arrange
		_managementApi = Substitute.For<IManagementApi>();
		_managementApi.ListUsersAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Fail<IReadOnlyList<UserSummary>>("Something.Unexpected", "auth0-own-error-text-7f3b"));

		// Act
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();

		// Assert
		cut.WaitForAssertion(() => cut.Find("[role='alert']").TextContent.Should()
			.Contain("The Users couldn't be loaded. Try again later."));
		cut.FindAll("table").Should().BeEmpty();
		cut.Markup.Should().NotContain("auth0-own-error-text-7f3b");
	}

	[Fact]
	public void Render_UserWithoutRoles_ShowsNoneInRolesCell()
	{
		// Arrange
		AddUsers(new UserSummary("auth0|ada", "Ada Lovelace", "ada@example.com"));

		// Act
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("tbody tr").Should().ContainSingle());
		IElement rolesCell = cut.Find("tbody tr").QuerySelectorAll("td")[2];
		rolesCell.TextContent.Trim().Should().Be("None");
		rolesCell.QuerySelectorAll("span").Should().BeEmpty();
		rolesCell.ClassList.Should().Contain(["italic", "text-slate-600", "dark:text-slate-300"]);
	}

	[Fact]
	public void Render_UsersLoaded_TableHasVisuallyHiddenCaption()
	{
		// Arrange
		AddUsers(new UserSummary("auth0|ada", "Ada Lovelace", "ada@example.com"));

		// Act
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("table").Should().ContainSingle());
		IElement caption = cut.Find("table > caption");
		caption.TextContent.Trim().Should().Be("Users of the Tenant and their Roles");
		caption.ClassList.Should().Contain("sr-only");
	}

	[Fact]
	public void Render_UsersLoaded_TableWrapperIsFocusableRegionNamedByCaption()
	{
		// Arrange
		AddUsers(new UserSummary("auth0|ada", "Ada Lovelace", "ada@example.com"));

		// Act
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("table").Should().ContainSingle());
		IElement wrapper = cut.Find("table").ParentElement!;
		string? captionId = cut.Find("table > caption").Id;
		captionId.Should().NotBeNullOrEmpty();
		wrapper.GetAttribute("tabindex").Should().Be("0");
		wrapper.GetAttribute("role").Should().Be("region");
		wrapper.GetAttribute("aria-labelledby").Should().Be(captionId);
		wrapper.ClassList.Should().Contain(
			["focus-visible:outline-2", "focus-visible:outline-accent-500", "dark:focus-visible:outline-accent-300"]);
	}

	[Theory]
	[MemberData(nameof(NameAndEmailColumns))]
	public void Render_UsersLoaded_NameAndEmailCellsStayOnOneLineOnlyInANarrowRegion(Column column)
	{
		// Arrange
		AddUsers(new UserSummary("auth0|ada", "Ada Lovelace", "ada@example.com"));

		// Act
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("tbody tr").Should().ContainSingle());
		IElement cell = Cell(cut.Find("tbody tr"), column);
		cell.ClassList.Should().Contain("@max-3xl:whitespace-nowrap");
		cell.ClassList.Should().NotContain("whitespace-nowrap").And.NotContain("@3xl:whitespace-nowrap");
	}

	[Fact]
	public void Render_UsersLoaded_EmailCellWrapsAnywhereOnlyInAWideRegion()
	{
		// Arrange
		AddUsers(new UserSummary("auth0|ada", "Ada Lovelace", "ada@example.com"));

		// Act
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("tbody tr").Should().ContainSingle());
		IElement cell = Cell(cut.Find("tbody tr"), Column.Email);
		cell.ClassList.Should().Contain("@3xl:wrap-anywhere");
		cell.ClassList.Should().NotContain("wrap-anywhere");
	}

	[Fact]
	public void Render_Always_LeadNamesTheTenantsUsersAndTheirLimit()
	{
		// Arrange
		// The Tenant is empty: the lead doesn't depend on what loads.

		// Act
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();

		// Assert
		string lead = cut.Find("header > p").TextContent.Trim();
		lead.Should().Be("The Tenant's Users and the Roles assigned to them. The list shows at most 1,000 Users.");
		lead.Should().NotContain("Every User").And.NotContain("member");
	}

	[Fact]
	public void Render_UsersLoaded_PageLoadingMessageIsSiblingHiddenUnlessOnlyChild()
	{
		// Arrange
		AddUsers(new UserSummary("auth0|ada", "Ada Lovelace", "ada@example.com"));

		// Act
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("table").Should().ContainSingle());
		IElement message = cut.FindAll("p").Should()
			.ContainSingle(paragraph => paragraph.TextContent.Trim() == "Loading the Users list…").Subject;
		IElement wrapper = cut.Find("table").ParentElement!;
		message.ParentElement.Should().BeSameAs(wrapper.ParentElement);
		message.ClassList.Should().Contain(["hidden", "only:block"]);
	}

	private static void AssertRow(IElement row, string name, string email, params string[] roles)
	{
		IElement[] cells = [.. row.QuerySelectorAll("td")];
		cells[0].TextContent.Trim().Should().Be(name);
		cells[1].TextContent.Trim().Should().Be(email);
		cells[2].QuerySelectorAll("span").Select(badge => badge.TextContent.Trim()).Should().Equal(roles);
	}

	private static IElement Cell(IElement row, Column column) => row.QuerySelectorAll("td")[(int)column];

	private void AddUsers(params UserSummary[] users)
	{
		foreach (UserSummary user in users)
		{
			_tenant.AddUser(user);
		}
	}

	private void AddRoles(params RoleSummary[] roles)
	{
		foreach (RoleSummary role in roles)
		{
			_tenant.AddRole(role);
		}
	}

	private void AddMembers(string roleId, params UserSummary[] members)
	{
		foreach (UserSummary member in members)
		{
			_tenant.AddMember(roleId, member.Id);
		}
	}
}
