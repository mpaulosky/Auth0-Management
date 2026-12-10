// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersPageRevalidationTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;

using Bunit.TestDoubles;

using Domain.Abstractions;
using Domain.Constants;

using FluentValidation;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

using UI.Components.Features.Users;
using UI.InMemory;

namespace UI.Tests.Unit.Components.Features.Users;

/// <summary>
///   The open Users page when the circuit's authentication state changes, as it does when Admin revalidation fails.
/// </summary>
public class UsersPageRevalidationTests : BunitContext
{
	private static readonly UserSummary s_admin = new("auth0|ada", "Ada Lovelace", "ada@example.com");
	private static readonly UserSummary s_grace = new("auth0|grace", "Grace Hopper", "grace@example.com");

	private static readonly RoleSummary s_adminRole = new("rol_admin", ApplicationConstants.AdminRole);

	// The signed-in Admin holds the Admin Role through the Tenant's memberships, which the handlers confirm.
	private readonly InMemoryTenant _tenant = new InMemoryTenant()
		.AddUser(s_admin)
		.AddRole(s_adminRole)
		.AddMember(s_adminRole.Id, s_admin.Id);

	private readonly BunitAuthorizationContext _authorization;

	// The page's Management API: the Tenant, unless a test points it at its own stub before it renders.
	private IManagementApi _managementApi;

	public UsersPageRevalidationTests()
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
		_authorization = AddAuthorization();
		_authorization
			.SetAuthorized(s_admin.Name!)
			.SetRoles(ApplicationConstants.AdminRole)
			.SetClaims(new Claim(ClaimTypes.NameIdentifier, s_admin.Id));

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
		_tenant.AddUser(s_grace);
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();
		cut.WaitForAssertion(() => cut.FindAll("tbody tr").Should().HaveCount(2));

		// Act
		LoseAdminAccess(newState);

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("table").Should().BeEmpty());
		cut.Markup.Should().NotContain(s_grace.Name!).And.NotContain(s_grace.Email!)
			.And.NotContain(s_admin.Name!).And.NotContain(s_admin.Email!);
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
		_managementApi = Substitute.For<IManagementApi>();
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
		_tenant.AddUser(s_grace);
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();
		cut.WaitForAssertion(() => cut.FindAll("tbody tr").Should().HaveCount(2));

		// Act
		_authorization
			.SetAuthorized(s_admin.Name!)
			.SetRoles(ApplicationConstants.AdminRole)
			.SetClaims(new Claim(ClaimTypes.NameIdentifier, s_admin.Id));

		// Assert
		cut.FindAll("tbody tr").Should().HaveCount(2)
			.And.ContainSingle(row => row.TextContent.Contains(s_admin.Email!, StringComparison.Ordinal))
			.And.ContainSingle(row => row.TextContent.Contains(s_grace.Email!, StringComparison.Ordinal));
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
				_authorization
					.SetAuthorized(s_admin.Name!)
					.SetRoles("Viewer")
					.SetClaims(new Claim(ClaimTypes.NameIdentifier, s_admin.Id));

				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(newState), newState, "Unknown lost-Admin state.");
		}
	}
}
