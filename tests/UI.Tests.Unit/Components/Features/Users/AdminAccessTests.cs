// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminAccessTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Unit
// =============================================

using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.Extensions.Logging;

using UI.Components.Features.Users;

using TestContext = Xunit.TestContext;

namespace UI.Tests.Unit.Components.Features.Users;

public class AdminAccessTests
{
	private const string AdminUserId = "auth0|ada";
	private const string UserName = "Ada Lovelace";
	private const string UserEmail = "ada@example.com";
	private const string Auth0Message = "a failure message from the boundary";

	private const string RoleChangeForbiddenTemplate =
		"Confirming a Role change's Admin caller failed with {ErrorCode}; their access is removed because the Machine " +
		"to Machine application isn't allowed the call";

	private const string RevalidationForbiddenTemplate =
		"Revalidating an Admin's access failed with {ErrorCode}; their access is removed because the Machine to Machine " +
		"application isn't allowed the call";

	private const string RevalidationTransientTemplate =
		"Revalidating an Admin's access failed with {ErrorCode}; their access stays until the next check";

	// Principals.
	private const string SignedOut = "signed out";
	private const string SignedInWithoutAdminRole = "signed in without the Admin Role";
	private const string SignedInWithNoRole = "signed in with no Role";
	private const string UnauthenticatedWithAdminRole = "unauthenticated with the Admin Role and an identifier";
	private const string AdminWithoutNameIdentifier = "Admin without a NameIdentifier";
	private const string AdminWithEmptyNameIdentifier = "Admin with an empty NameIdentifier";
	private const string AdminWithSpaceNameIdentifier = "Admin with a space for a NameIdentifier";
	private const string AdminWithTabNameIdentifier = "Admin with a tab for a NameIdentifier";

	// What the Tenant answers for the Admin's Roles.
	private const string OnlyViewerRole = "only the Viewer Role";
	private const string RolesNamedLikeAdmin = "Roles named like Admin but not exactly";
	private const string NoRoles = "no Roles";
	private const string AdminRoleOnly = "the Admin Role only";
	private const string ViewerAndAdminRoles = "Viewer and the Admin Role";

	private readonly IManagementApi _managementApi = Substitute.For<IManagementApi>();
	private readonly AdminRemovals _removals = new(new SettableTimeProvider(DateTimeOffset.UnixEpoch));
	private readonly CapturingLogger<AdminAccess> _logger = new();

	public static TheoryData<string> RoleChangeCallersNotAdminByClaims =>
	[
		SignedOut, SignedInWithoutAdminRole, AdminWithoutNameIdentifier, AdminWithEmptyNameIdentifier,
		AdminWithSpaceNameIdentifier, AdminWithTabNameIdentifier,
	];

	public static TheoryData<string> AdminRoleGoneInTenant =>
		[OnlyViewerRole, RolesNamedLikeAdmin, NoRoles, ManagementApiErrors.UserNotFound];

	public static TheoryData<string> LookupFailuresOtherThanNotFound =>
	[
		ManagementApiErrors.Forbidden, ManagementApiErrors.RateLimited, ManagementApiErrors.Unavailable,
		ManagementApiErrors.RoleNotFound,
	];

	public static TheoryData<string> StillAdminInTenant => [AdminRoleOnly, ViewerAndAdminRoles];

	public static TheoryData<string> AdminAccessLosses =>
		[OnlyViewerRole, RolesNamedLikeAdmin, NoRoles, ManagementApiErrors.UserNotFound, ManagementApiErrors.Forbidden];

	public static TheoryData<string> TransientFailures =>
		[ManagementApiErrors.RateLimited, ManagementApiErrors.Unavailable, ManagementApiErrors.RoleNotFound];

	public static TheoryData<string> RoleChangeChecksLosingNothing =>
	[
		SignedOut, SignedInWithoutAdminRole, AdminWithoutNameIdentifier, AdminWithEmptyNameIdentifier,
		AdminWithSpaceNameIdentifier, AdminWithTabNameIdentifier, AdminRoleOnly, ViewerAndAdminRoles,
		ManagementApiErrors.RateLimited, ManagementApiErrors.Unavailable, ManagementApiErrors.RoleNotFound,
	];

	public static TheoryData<string> RoleChangeChecksNotForbidden =>
	[
		SignedOut, SignedInWithoutAdminRole, AdminWithoutNameIdentifier, AdminWithEmptyNameIdentifier,
		AdminWithSpaceNameIdentifier, AdminWithTabNameIdentifier, OnlyViewerRole, RolesNamedLikeAdmin, NoRoles,
		ManagementApiErrors.UserNotFound, AdminRoleOnly, ViewerAndAdminRoles, ManagementApiErrors.RateLimited,
		ManagementApiErrors.Unavailable, ManagementApiErrors.RoleNotFound,
	];

	public static TheoryData<string> PrincipalsNotAdmin =>
		[SignedInWithoutAdminRole, SignedInWithNoRole, UnauthenticatedWithAdminRole];

	public static TheoryData<string> AdminsWithoutUsableIdentifier =>
	[
		AdminWithoutNameIdentifier, AdminWithEmptyNameIdentifier, AdminWithSpaceNameIdentifier,
		AdminWithTabNameIdentifier,
	];

	public static TheoryData<string> RevalidationsLosingNothing =>
	[
		SignedInWithoutAdminRole, SignedInWithNoRole, UnauthenticatedWithAdminRole, AdminWithoutNameIdentifier,
		AdminWithEmptyNameIdentifier, AdminWithSpaceNameIdentifier, AdminWithTabNameIdentifier,
		ManagementApiErrors.RateLimited, ManagementApiErrors.Unavailable, ManagementApiErrors.RoleNotFound,
		AdminRoleOnly, ViewerAndAdminRoles,
	];

	public static TheoryData<string> RevalidationsWithNoFailureToReport =>
	[
		SignedInWithoutAdminRole, SignedInWithNoRole, UnauthenticatedWithAdminRole, AdminWithoutNameIdentifier,
		AdminWithEmptyNameIdentifier, AdminWithSpaceNameIdentifier, AdminWithTabNameIdentifier, OnlyViewerRole,
		RolesNamedLikeAdmin, NoRoles, ManagementApiErrors.UserNotFound, AdminRoleOnly, ViewerAndAdminRoles,
	];

	[Theory]
	[MemberData(nameof(RoleChangeCallersNotAdminByClaims))]
	public async Task ConfirmRoleChangeCallerAsync_CallerNotAdminByClaims_FailsWithAdminRequiredWithoutCallingManagementApi(
		string caller)
	{
		// Arrange
		ClaimsPrincipal principal = Principal(caller);

		// Act
		Result result = await CreateAccess().ConfirmRoleChangeCallerAsync(principal,
			TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue(caller);
		result.Error.Should().Be(new ResultError(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage));
		_managementApi.ReceivedCalls().Should().BeEmpty();
	}

	[Theory]
	[MemberData(nameof(AdminRoleGoneInTenant))]
	public async Task ConfirmRoleChangeCallerAsync_AdminRoleGoneInTenant_FailsWithAdminRequired(string tenant)
	{
		// Arrange
		SetTenant(tenant);

		// Act
		Result result = await CreateAccess().ConfirmRoleChangeCallerAsync(Admin(),
			TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue(tenant);
		result.Error.Should().Be(new ResultError(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage));
	}

	[Theory]
	[MemberData(nameof(LookupFailuresOtherThanNotFound))]
	public async Task ConfirmRoleChangeCallerAsync_LookupFailsOtherThanNotFound_ReturnsThatFailure(string code)
	{
		// Arrange
		SetTenant(code);

		// Act
		Result result = await CreateAccess().ConfirmRoleChangeCallerAsync(Admin(),
			TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(code, Auth0Message));
	}

	[Theory]
	[MemberData(nameof(StillAdminInTenant))]
	public async Task ConfirmRoleChangeCallerAsync_StillAdminInTenant_SucceedsWithOneLookup(string tenant)
	{
		// Arrange
		SetTenant(tenant);

		// Act
		Result result = await CreateAccess().ConfirmRoleChangeCallerAsync(Admin(),
			TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue(tenant);
		_managementApi.ReceivedCalls().Should().ContainSingle();
		await _managementApi.Received(1).ListUserRolesAsync(AdminUserId, Arg.Any<CancellationToken>());
	}

	[Theory]
	[MemberData(nameof(AdminAccessLosses))]
	public async Task ConfirmRoleChangeCallerAsync_AdminAccessLost_RemembersRemoval(string tenant)
	{
		// Arrange
		SetTenant(tenant);

		// Act
		await CreateAccess().ConfirmRoleChangeCallerAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		_removals.Contains(AdminUserId).Should().BeTrue(tenant);
	}

	[Theory]
	[MemberData(nameof(RoleChangeChecksLosingNothing))]
	public async Task ConfirmRoleChangeCallerAsync_NoAdminAccessLost_RemembersNothing(string scenario)
	{
		// Arrange
		ClaimsPrincipal principal = Arrange(scenario);

		// Act
		await CreateAccess().ConfirmRoleChangeCallerAsync(principal, TestContext.Current.CancellationToken);

		// Assert
		AssertNothingRemembered(scenario);
	}

	[Fact]
	public async Task ConfirmRoleChangeCallerAsync_LookupForbidden_LogsErrorWithCodeAndNoUserData()
	{
		// Arrange
		SetTenant(ManagementApiErrors.Forbidden);

		// Act
		await CreateAccess().ConfirmRoleChangeCallerAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		LogEntry entry = _logger.Entries.Should().ContainSingle().Subject;
		entry.Level.Should().Be(LogLevel.Error);
		entry.State.Should().ContainKey("ErrorCode").WhoseValue.Should().Be(ManagementApiErrors.Forbidden);
		entry.Template.Should().Be(RoleChangeForbiddenTemplate);
		entry.Message.TrimEnd().Should()
			.Be(RoleChangeForbiddenTemplate.Replace("{ErrorCode}", ManagementApiErrors.Forbidden, StringComparison.Ordinal));
		entry.Message.Should().NotContain(AdminUserId);
		entry.Message.Should().NotContainEquivalentOf("Bearer");
		entry.Message.Should().NotContainEquivalentOf("token");
		entry.Message.Should().NotContainEquivalentOf("secret");
	}

	[Theory]
	[MemberData(nameof(RoleChangeChecksNotForbidden))]
	public async Task ConfirmRoleChangeCallerAsync_CheckNotForbidden_LogsNothing(string scenario)
	{
		// Arrange
		ClaimsPrincipal principal = Arrange(scenario);

		// Act
		await CreateAccess().ConfirmRoleChangeCallerAsync(principal, TestContext.Current.CancellationToken);

		// Assert
		_logger.Entries.Should().BeEmpty(scenario);
	}

	// A cancellation the caller asked for propagates rather than being taken for a failed lookup.
	[Fact]
	public async Task ConfirmRoleChangeCallerAsync_CallerCancels_ThrowsOperationCanceledException()
	{
		// Arrange
		using CancellationTokenSource cancellation = new();
		await cancellation.CancelAsync();
		SetCancelledLookup();

		// Act
		Func<Task> act = () => CreateAccess().ConfirmRoleChangeCallerAsync(Admin(), cancellation.Token);

		// Assert
		await act.Should().ThrowAsync<OperationCanceledException>();
		_removals.Contains(AdminUserId).Should().BeFalse();
		_logger.Entries.Should().BeEmpty();
	}

	[Theory]
	[MemberData(nameof(PrincipalsNotAdmin))]
	public async Task IsStillValidAsync_PrincipalNotAdmin_ReturnsTrueWithoutCallingManagementApi(string scenario)
	{
		// Arrange
		ClaimsPrincipal principal = Principal(scenario);

		// Act
		bool valid = await CreateAccess().IsStillValidAsync(principal, TestContext.Current.CancellationToken);

		// Assert
		valid.Should().BeTrue(scenario);
		_managementApi.ReceivedCalls().Should().BeEmpty();
	}

	[Theory]
	[MemberData(nameof(AdminsWithoutUsableIdentifier))]
	public async Task IsStillValidAsync_AdminWithoutUsableIdentifier_ReturnsFalseWithoutCallingManagementApi(
		string scenario)
	{
		// Arrange
		ClaimsPrincipal principal = Principal(scenario);

		// Act
		bool valid = await CreateAccess().IsStillValidAsync(principal, TestContext.Current.CancellationToken);

		// Assert
		valid.Should().BeFalse(scenario);
		_managementApi.ReceivedCalls().Should().BeEmpty();
	}

	[Theory]
	[MemberData(nameof(AdminAccessLosses))]
	public async Task IsStillValidAsync_AdminAccessLost_ReturnsFalse(string tenant)
	{
		// Arrange
		SetTenant(tenant);

		// Act
		bool valid = await CreateAccess().IsStillValidAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		valid.Should().BeFalse(tenant);
	}

	[Theory]
	[MemberData(nameof(TransientFailures))]
	public async Task IsStillValidAsync_LookupFailsTransiently_ReturnsTrue(string code)
	{
		// Arrange
		SetTenant(code);

		// Act
		bool valid = await CreateAccess().IsStillValidAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		valid.Should().BeTrue(code);
	}

	[Theory]
	[MemberData(nameof(StillAdminInTenant))]
	public async Task IsStillValidAsync_StillAdminInTenant_ReturnsTrueWithOneLookup(string tenant)
	{
		// Arrange
		SetTenant(tenant);

		// Act
		bool valid = await CreateAccess().IsStillValidAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		valid.Should().BeTrue(tenant);
		_managementApi.ReceivedCalls().Should().ContainSingle();
		await _managementApi.Received(1).ListUserRolesAsync(AdminUserId, Arg.Any<CancellationToken>());
		await _managementApi.DidNotReceive().ListRolesAsync(Arg.Any<CancellationToken>());
		await _managementApi.DidNotReceive().ListRoleMembersAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	[Theory]
	[MemberData(nameof(AdminAccessLosses))]
	public async Task IsStillValidAsync_AdminAccessLost_RemembersRemoval(string tenant)
	{
		// Arrange
		SetTenant(tenant);

		// Act
		await CreateAccess().IsStillValidAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		_removals.Contains(AdminUserId).Should().BeTrue(tenant);
	}

	[Theory]
	[MemberData(nameof(RevalidationsLosingNothing))]
	public async Task IsStillValidAsync_NoAdminAccessLost_RemembersNothing(string scenario)
	{
		// Arrange
		ClaimsPrincipal principal = Arrange(scenario);

		// Act
		await CreateAccess().IsStillValidAsync(principal, TestContext.Current.CancellationToken);

		// Assert
		AssertNothingRemembered(scenario);
	}

	[Theory]
	[MemberData(nameof(TransientFailures))]
	public async Task IsStillValidAsync_LookupFailsTransiently_LogsWarningWithCodeAndNoSecrets(string code)
	{
		// Arrange
		SetTenant(code);

		// Act
		await CreateAccess().IsStillValidAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		LogEntry entry = _logger.Entries.Should().ContainSingle().Subject;
		entry.Level.Should().Be(LogLevel.Warning);
		entry.Template.Should().Be(RevalidationTransientTemplate);
		entry.Message.TrimEnd().Should()
			.Be(RevalidationTransientTemplate.Replace("{ErrorCode}", code, StringComparison.Ordinal));
		entry.Message.Should().NotContainAny(UserName, UserEmail, "Bearer", "token", "secret");
	}

	[Fact]
	public async Task IsStillValidAsync_LookupForbidden_LogsErrorWithCodeAndNoSecrets()
	{
		// Arrange
		SetTenant(ManagementApiErrors.Forbidden);

		// Act
		await CreateAccess().IsStillValidAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		LogEntry entry = _logger.Entries.Should().ContainSingle().Subject;
		entry.Level.Should().Be(LogLevel.Error);
		entry.Template.Should().Be(RevalidationForbiddenTemplate);
		entry.Message.TrimEnd().Should()
			.Be(RevalidationForbiddenTemplate.Replace("{ErrorCode}", ManagementApiErrors.Forbidden,
				StringComparison.Ordinal));
		entry.Message.Should().NotContainAny(UserName, UserEmail, "Bearer", "token", "secret");
	}

	[Theory]
	[MemberData(nameof(RevalidationsWithNoFailureToReport))]
	public async Task IsStillValidAsync_NoFailureToReport_LogsNothing(string scenario)
	{
		// Arrange
		ClaimsPrincipal principal = Arrange(scenario);

		// Act
		await CreateAccess().IsStillValidAsync(principal, TestContext.Current.CancellationToken);

		// Assert
		_logger.Entries.Should().BeEmpty(scenario);
	}

	// A cancellation the caller asked for propagates rather than being swallowed as a failed call that keeps the state.
	[Fact]
	public async Task IsStillValidAsync_CallerCancels_ThrowsOperationCanceledException()
	{
		// Arrange
		using CancellationTokenSource cancellation = new();
		await cancellation.CancelAsync();
		SetCancelledLookup();

		// Act
		Func<Task> act = () => CreateAccess().IsStillValidAsync(Admin(), cancellation.Token);

		// Assert
		await act.Should().ThrowAsync<OperationCanceledException>();
		_removals.Contains(AdminUserId).Should().BeFalse();
		_logger.Entries.Should().BeEmpty();
	}

	private static ClaimsPrincipal Admin(string? userId = AdminUserId)
	{
		List<Claim> claims =
		[
			new(ClaimTypes.Name, UserName),
			new(ClaimTypes.Email, UserEmail),
			new(ClaimTypes.Role, ApplicationConstants.AdminRole),
		];
		if (userId is not null)
		{
			claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));
		}

		return SignedIn([.. claims]);
	}

	private static ClaimsPrincipal SignedIn(params Claim[] claims)
	{
		return new ClaimsPrincipal(new ClaimsIdentity(claims, "Cookies"));
	}

	// The principal a scenario names, or the Admin with an identifier when it names what the Tenant answers.
	private static ClaimsPrincipal Principal(string scenario)
	{
		return scenario switch
		{
			SignedOut => new ClaimsPrincipal(new ClaimsIdentity()),
			SignedInWithoutAdminRole => SignedIn(
				new Claim(ClaimTypes.NameIdentifier, AdminUserId), new Claim(ClaimTypes.Role, "Viewer")),
			SignedInWithNoRole => SignedIn(new Claim(ClaimTypes.NameIdentifier, AdminUserId)),

			// Claims without an authentication type make an unauthenticated identity, even with the Admin Role.
			UnauthenticatedWithAdminRole => new ClaimsPrincipal(new ClaimsIdentity([
				new Claim(ClaimTypes.NameIdentifier, AdminUserId),
				new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole),
			])),
			AdminWithoutNameIdentifier => Admin(null),
			AdminWithEmptyNameIdentifier => Admin(""),
			AdminWithSpaceNameIdentifier => Admin(" "),
			AdminWithTabNameIdentifier => Admin("\t"),
			_ => Admin(),
		};
	}

	private static string? BlankIdentifier(string scenario)
	{
		return scenario switch
		{
			AdminWithSpaceNameIdentifier => " ",
			AdminWithTabNameIdentifier => "\t",
			_ => null,
		};
	}

	// Sets the Tenant's answer for the Admin's Roles to whatever a scenario names, then returns its principal.
	private ClaimsPrincipal Arrange(string scenario)
	{
		SetTenant(scenario);

		return Principal(scenario);
	}

	private void AssertNothingRemembered(string scenario)
	{
		_removals.Contains(AdminUserId).Should().BeFalse(scenario);

		// An empty identifier can't be looked up, and remembering one would throw.
		if (BlankIdentifier(scenario) is { } blank)
		{
			_removals.Contains(blank).Should().BeFalse(scenario);
		}
	}

	private AdminAccess CreateAccess()
	{
		return new AdminAccess(_managementApi, _removals, _logger);
	}

	// Answers the lookup of the Admin's Roles with the Roles a scenario names, or fails it with the code it names. A
	// scenario about the principal still gets an Admin answer, so a call that shouldn't happen would succeed.
	private void SetTenant(string scenario)
	{
		RoleSummary admin = new("rol_admin", ApplicationConstants.AdminRole);
		RoleSummary viewer = new("rol_viewer", "Viewer");
		RoleSummary[]? roles = scenario switch
		{
			OnlyViewerRole => [viewer],
			RolesNamedLikeAdmin => [new RoleSummary("rol_admins", "Admins"), new RoleSummary("rol_lower", "admin")],
			NoRoles => [],
			AdminRoleOnly => [admin],
			ViewerAndAdminRoles => [viewer, admin],
			_ when scenario.Contains('.', StringComparison.Ordinal) => null,
			_ => [admin],
		};

		_managementApi.ListUserRolesAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(roles is null
				? Result.Fail<IReadOnlyList<RoleSummary>>(scenario, Auth0Message)
				: Result.Ok<IReadOnlyList<RoleSummary>>(roles));
	}

	private void SetCancelledLookup()
	{
		_managementApi.ListUserRolesAsync(AdminUserId, Arg.Any<CancellationToken>())
			.Returns<Task<Result<IReadOnlyList<RoleSummary>>>>(call =>
				Task.FromCanceled<Result<IReadOnlyList<RoleSummary>>>(call.Arg<CancellationToken>()));
	}
}
