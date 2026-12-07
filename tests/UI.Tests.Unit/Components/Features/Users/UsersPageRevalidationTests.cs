// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersPageRevalidationTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Unit
// =============================================

using Bunit.TestDoubles;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

using UI.Components.Features.Users;

namespace UI.Tests.Unit.Components.Features.Users;

/// <summary>
///   The open Users page when the circuit's authentication state changes, as it does when Admin revalidation fails.
/// </summary>
public class UsersPageRevalidationTests : BunitContext
{
	private readonly IManagementApi _managementApi = Substitute.For<IManagementApi>();

	private readonly BunitAuthorizationContext _authorization;

	public UsersPageRevalidationTests()
	{
		Services.AddSingleton(_managementApi);
		Services.AddScoped<GetUsersHandler>();
		_authorization = AddAuthorization();
		_authorization.SetAuthorized("Ada Lovelace").SetRoles(ApplicationConstants.AdminRole);

		// The renderer comes last: bUnit takes no more services once it's resolved.
		SetRendererInfo(new RendererInfo("Server", isInteractive: true));
	}

	public static TheoryData<string> LostAdminStates => ["signed out", "signed in without the Admin Role"];

	[Theory]
	[MemberData(nameof(LostAdminStates))]
	public void AuthenticationStateChanged_AdminAccessLost_HidesTheLoadedUsers(string newState)
	{
		// Arrange
		UserSummary grace = new("auth0|grace", "Grace Hopper", "grace@example.com");
		_managementApi.ListUsersAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>([grace]));
		_managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([]));
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();
		cut.WaitForAssertion(() => cut.FindAll("tbody tr").Should().ContainSingle());

		// Act
		LoseAdminAccess(newState);

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("table").Should().BeEmpty());
		cut.Markup.Should().NotContain("Grace Hopper").And.NotContain("grace@example.com");
		cut.Find("[role='alert']").TextContent.Should().Contain("You no longer have Admin access");
	}

	[Fact]
	public void AuthenticationStateChanged_AdminAccessLostWhileLoading_CancelsTheLoadAndShowsNoUsers()
	{
		// Arrange
		TaskCompletionSource<Result<IReadOnlyList<UserSummary>>> pending = new();
		CancellationToken loadToken = CancellationToken.None;
		_managementApi.ListUsersAsync(Arg.Do<CancellationToken>(token => loadToken = token)).Returns(pending.Task);
		_managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([]));
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();

		// Act
		_authorization.SetNotAuthorized();

		// Assert
		cut.WaitForAssertion(() => loadToken.IsCancellationRequested.Should().BeTrue());
		pending.SetResult(Result.Ok<IReadOnlyList<UserSummary>>([new UserSummary("auth0|grace", "Grace Hopper", null)]));
		cut.WaitForAssertion(() => cut.Find("[role='alert']").TextContent.Should()
			.Contain("You no longer have Admin access"));
		cut.FindAll("table").Should().BeEmpty();
		cut.Markup.Should().NotContain("Grace Hopper");
	}

	[Fact]
	public void AuthenticationStateChanged_StillAdmin_KeepsTheUsers()
	{
		// Arrange
		UserSummary grace = new("auth0|grace", "Grace Hopper", "grace@example.com");
		_managementApi.ListUsersAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>([grace]));
		_managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([]));
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();
		cut.WaitForAssertion(() => cut.FindAll("tbody tr").Should().ContainSingle());

		// Act
		_authorization.SetAuthorized("Ada Lovelace").SetRoles(ApplicationConstants.AdminRole);

		// Assert
		cut.FindAll("tbody tr").Should().ContainSingle();
		cut.FindAll("[role='alert']").Should().BeEmpty();
	}

	private void LoseAdminAccess(string newState)
	{
		if (newState == "signed out")
		{
			_authorization.SetNotAuthorized();

			return;
		}

		_authorization.SetAuthorized("Ada Lovelace").SetRoles("Viewer");
	}
}
