// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersPageRevalidationTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Unit
// =============================================

using System.Diagnostics.CodeAnalysis;

using Bunit.TestDoubles;

using Domain.Abstractions;
using Domain.Constants;

using FluentValidation;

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
		Services.AddSingleton<IValidator<AssignRoleCommand>, AssignRoleCommandValidator>();
		Services.AddSingleton<IValidator<RemoveRoleCommand>, RemoveRoleCommandValidator>();
		Services.AddScoped<AssignRoleHandler>();
		Services.AddScoped<RemoveRoleHandler>();
		Services.AddSingleton(new AdminRemovals(TimeProvider.System));
		Services.AddScoped<AdminAccess>();
		_authorization = AddAuthorization();
		_authorization.SetAuthorized("Ada Lovelace").SetRoles(ApplicationConstants.AdminRole);

		// The renderer comes last: bUnit takes no more services once it's resolved.
		SetRendererInfo(new RendererInfo("Server", isInteractive: true));
	}

	/// <summary>How the Admin loses Admin access in a test.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum LostAdminState
	{
		SignedOut,
		SignedInWithoutAdminRole,
	}

	public static TheoryData<LostAdminState> LostAdminStates =>
		[LostAdminState.SignedOut, LostAdminState.SignedInWithoutAdminRole];

	[Theory]
	[MemberData(nameof(LostAdminStates))]
	public void AuthenticationStateChanged_AdminAccessLost_HidesTheLoadedUsers(LostAdminState newState)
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

	public static TheoryData<Result<IReadOnlyList<UserSummary>>> LateLoadResults =>
	[
		Result.Ok<IReadOnlyList<UserSummary>>([new UserSummary("auth0|grace", "Grace Hopper", null)]),
		Result.Fail<IReadOnlyList<UserSummary>>(ManagementApiErrors.RateLimited, "a late failure"),
	];

	// The Management API may not honor the cancellation in time, so the load can still finish after access ended. Either
	// way, the access-lost message stays: a late failure doesn't replace it with a load-failure message.
	[Theory]
	[MemberData(nameof(LateLoadResults))]
	public void AuthenticationStateChanged_AdminAccessLostWhileLoading_CancelsTheLoadAndShowsNoUsers(
		Result<IReadOnlyList<UserSummary>> lateResult)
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
		pending.SetResult(lateResult);
		cut.WaitForAssertion(() => cut.Find("[role='alert']").TextContent.Should()
			.Contain("You no longer have Admin access"));
		cut.FindAll("table").Should().BeEmpty();
		cut.Markup.Should().NotContain("Grace Hopper")
			.And.NotContain(ManagementApiErrors.RateLimitedMessage)
			.And.NotContain("The Users couldn't be loaded");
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

	private void LoseAdminAccess(LostAdminState newState)
	{
		switch (newState)
		{
			case LostAdminState.SignedOut:
				_authorization.SetNotAuthorized();

				break;
			case LostAdminState.SignedInWithoutAdminRole:
				_authorization.SetAuthorized("Ada Lovelace").SetRoles("Viewer");

				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(newState), newState, "Unknown lost-Admin state.");
		}
	}
}
