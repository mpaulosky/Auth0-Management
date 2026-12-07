// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersPageTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Unit
// =============================================

using AngleSharp.Dom;

using Bunit.TestDoubles;

using Domain.Abstractions;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

using UI.Components.Features.Users;

namespace UI.Tests.Unit.Components.Features.Users;

public class UsersPageTests : BunitContext
{
	private const string NotSet = "Not set";

	private readonly IManagementApi _managementApi = Substitute.For<IManagementApi>();

	private readonly BunitPersistentComponentState _persistentState;

	public UsersPageTests()
	{
		Services.AddSingleton(_managementApi);
		Services.AddScoped<GetUsersHandler>();

		// The page keeps its prerendered outcome in PersistentComponentState, so every render needs it.
		_persistentState = this.AddBunitPersistentComponentState();

		// The page declares InteractiveServer, so bUnit needs to know which renderer it stands in for. It resolves the
		// renderer, after which bUnit takes no more services, so it comes last.
		SetRendererInfo(new RendererInfo("Server", isInteractive: true));
	}

	public static TheoryData<string, string> KnownFailures => new()
	{
		{ ManagementApiErrors.RateLimited, ManagementApiErrors.RateLimitedMessage },
		{ ManagementApiErrors.Forbidden, ManagementApiErrors.ForbiddenMessage },
		{ ManagementApiErrors.Unavailable, ManagementApiErrors.UnavailableMessage },
		{ ManagementApiErrors.RoleNotFound, ManagementApiErrors.RoleNotFoundMessage },
	};

	[Fact]
	public void Render_WhileLoading_ShowsLoadingState()
	{
		// Arrange
		TaskCompletionSource<Result<IReadOnlyList<UserSummary>>> pending = new();
		_managementApi.ListUsersAsync(Arg.Any<CancellationToken>()).Returns(pending.Task);

		// Act
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();

		// Assert
		cut.Markup.Should().Contain("Loading Users…");
		cut.FindAll("table").Should().BeEmpty();
	}

	[Fact]
	public async Task Dispose_WhileLoading_CancelsTheLoad()
	{
		// Arrange
		TaskCompletionSource<Result<IReadOnlyList<UserSummary>>> pending = new();
		CancellationToken loadToken = CancellationToken.None;
		_managementApi.ListUsersAsync(Arg.Do<CancellationToken>(token => loadToken = token)).Returns(pending.Task);
		Render<UsersPage>();

		// Act
		await DisposeComponentsAsync();

		// Assert
		loadToken.IsCancellationRequested.Should().BeTrue();
		pending.SetCanceled(loadToken);
	}

	[Fact]
	public void Render_NoUsers_ShowsEmptyState()
	{
		// Arrange
		SetUsers();
		SetRoles();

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
		SetUsers(ada, grace);
		SetRoles(new RoleSummary("rol_viewer", "Viewer"), new RoleSummary("rol_admin", "Admin"));
		SetMembers("rol_viewer", ada, grace);
		SetMembers("rol_admin", ada);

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
		SetUsers(new UserSummary("auth0|ada", name, email));
		SetRoles();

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

	[Theory]
	[InlineData(null)]
	[InlineData(ManagementApiErrors.RateLimited)]
	public void Render_PrerenderedOutcomePersisted_ShowsItWithoutLoadingAgain(string? failureCode)
	{
		// Arrange
		UserSummary ada = new("auth0|ada", "Ada Lovelace", "ada@example.com");
		if (failureCode is null)
		{
			SetUsers(ada);
			SetRoles(new RoleSummary("rol_admin", "Admin"));
			SetMembers("rol_admin", ada);
		}
		else
		{
			_managementApi.ListUsersAsync(Arg.Any<CancellationToken>())
				.Returns(Result.Fail<IReadOnlyList<UserSummary>>(failureCode, "auth0-own-error-text-2c9e"));
		}

		IRenderedComponent<UsersPage> prerendered = Render<UsersPage>();
		prerendered.WaitForAssertion(() => prerendered.Markup.Should().NotContain("Loading Users…"));
		string expected = failureCode is null
			? prerendered.Find("tbody").OuterHtml
			: prerendered.Find("[role='alert']").OuterHtml;
		_persistentState.TriggerOnPersisting();

		// Act
		IRenderedComponent<UsersPage> interactive = Render<UsersPage>();

		// Assert
		string markup = interactive.Markup;
		markup.Should().NotContain("Loading Users…");
		if (failureCode is null)
		{
			interactive.FindAll("tbody tr").Should().ContainSingle();
			interactive.Find("tbody").OuterHtml.Should().Be(expected);
		}
		else
		{
			interactive.Find("[role='alert']").OuterHtml.Should().Be(expected);
			interactive.Find("[role='alert']").TextContent.Should().Contain(ManagementApiErrors.RateLimitedMessage);
		}

		_managementApi.Received(1).ListUsersAsync(Arg.Any<CancellationToken>());
	}

	private static void AssertRow(IElement row, string name, string email, params string[] roles)
	{
		IElement[] cells = [.. row.QuerySelectorAll("td")];
		cells[0].TextContent.Trim().Should().Be(name);
		cells[1].TextContent.Trim().Should().Be(email);
		cells[2].QuerySelectorAll("span").Select(badge => badge.TextContent.Trim()).Should().Equal(roles);
	}

	private void SetUsers(params UserSummary[] users)
	{
		_managementApi.ListUsersAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>(users));
	}

	private void SetRoles(params RoleSummary[] roles)
	{
		_managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>(roles));
	}

	private void SetMembers(string roleId, params UserSummary[] members)
	{
		_managementApi.ListRoleMembersAsync(roleId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>(members));
	}
}
