// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersListModelTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.Extensions.DependencyInjection;

using UI.Components.Features.Users;
using UI.InMemory;

namespace UI.Tests.Unit.Components.Features.Users;

/// <summary>
///   The Users page's state and its order: loading, changing a Role and loading again, and losing Admin access part-way,
///   on the app's own handlers and cache over an in-memory Tenant.
/// </summary>
public sealed class UsersListModelTests : IDisposable
{
	private const string BoundaryText = "Auth0's own text, which the page never shows";

	private static readonly UserSummary s_ada = new("auth0|ada", "Ada Lovelace", "ada@example.com");
	private static readonly UserSummary s_grace = new("auth0|grace", "Grace Hopper", "grace@example.com");
	private static readonly RoleSummary s_adminRole = new("rol_admin", ApplicationConstants.AdminRole);
	private static readonly RoleSummary s_editor = new("rol_editor", "Editor");

	private static readonly ClaimsPrincipal s_admin = new(new ClaimsIdentity(
		[
			new Claim(ClaimTypes.NameIdentifier, s_ada.Id),
			new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole),
		],
		"Test"));

	private static readonly ClaimsPrincipal s_signedOut = new(new ClaimsIdentity());

	private static readonly ClaimsPrincipal s_notAdmin = new(new ClaimsIdentity(
		[new Claim(ClaimTypes.NameIdentifier, s_ada.Id)], "Test"));

	private readonly InMemoryTenant _tenant = new InMemoryTenant()
		.AddUser(s_ada)
		.AddUser(s_grace)
		.AddRole(s_adminRole)
		.AddRole(s_editor)
		.AddMember(s_adminRole.Id, s_ada.Id);

	private readonly CancellationTokenSource _page = new();

	private ServiceProvider? _provider;

	private IServiceScope? _scope;

	public void Dispose()
	{
		_page.Dispose();
		_scope?.Dispose();
		_provider?.Dispose();
	}

	[Fact]
	public async Task LoadAsync_Admin_LoadsTheUsersWithTheirRolesAndEveryRole()
	{
		// Arrange
		UsersListModel sut = Model(_tenant);

		// Act
		await sut.LoadAsync(s_admin, _page.Token);

		// Assert
		sut.IsLoading.Should().BeFalse();
		sut.ErrorMessage.Should().BeNull();
		sut.Users.Should().BeEquivalentTo([
			new UserWithRoles(s_ada.Id, s_ada.Name, s_ada.Email, [ApplicationConstants.AdminRole]),
			new UserWithRoles(s_grace.Id, s_grace.Name, s_grace.Email, []),
		]);
		sut.Roles.Should().Equal(s_adminRole, s_editor);
	}

	[Fact]
	public void IsLoading_BeforeTheLoad_IsTrue()
	{
		// Arrange
		UsersListModel sut = Model(_tenant);

		// Act
		bool loading = sut.IsLoading;

		// Assert
		loading.Should().BeTrue();
	}

	[Fact]
	public async Task LoadAsync_NoAuthenticationState_LoadsTheUsers()
	{
		// Arrange
		UsersListModel sut = Model(_tenant);

		// Act
		await sut.LoadAsync(null, _page.Token);

		// Assert
		sut.Users.Should().HaveCount(2);
		sut.AccessLost.Should().BeFalse();
	}

	public static TheoryData<ClaimsPrincipal> NotAdmins => [s_signedOut, s_notAdmin];

	[Theory]
	[MemberData(nameof(NotAdmins))]
	public async Task LoadAsync_NotAnAdmin_LosesAccessWithoutLoading(ClaimsPrincipal principal)
	{
		// Arrange
		UsersListModel sut = Model(_tenant);

		// Act
		await sut.LoadAsync(principal, _page.Token);

		// Assert
		sut.AccessLost.Should().BeTrue();
		sut.Users.Should().BeNull();
		sut.ErrorMessage.Should().Be(UsersListModel.AdminAccessLostMessage);
		_tenant.Calls.Should().BeEmpty();
	}

	[Theory]
	[InlineData(ManagementApiErrors.RateLimited, ManagementApiErrors.RateLimitedMessage)]
	[InlineData(ManagementApiErrors.Forbidden, ManagementApiErrors.ForbiddenMessage)]
	[InlineData(ManagementApiErrors.Unavailable, ManagementApiErrors.UnavailableMessage)]
	[InlineData(ManagementApiErrors.RoleNotFound, ManagementApiErrors.RoleNotFoundMessage)]
	[InlineData(ManagementApiErrors.UserNotFound, UsersListModel.GenericFailureMessage)]
	[InlineData("Auth0.Unexpected", UsersListModel.GenericFailureMessage)]
	public async Task LoadAsync_LoadFails_ShowsOnlyTheFixedMessageForItsCode(string code, string expected)
	{
		// Arrange
		IManagementApi managementApi = Forwarding(_tenant);
		managementApi.ListUsersAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Fail<IReadOnlyList<UserSummary>>(code, BoundaryText));
		UsersListModel sut = Model(managementApi);

		// Act
		await sut.LoadAsync(s_admin, _page.Token);

		// Assert
		sut.Users.Should().BeNull();
		sut.ErrorMessage.Should().Be(expected);
	}

	[Fact]
	public async Task LoadAsync_PageLeftWhileLoading_ShowsNothing()
	{
		// Arrange
		IManagementApi managementApi = Forwarding(_tenant);
		TaskCompletionSource<Result<IReadOnlyList<UserSummary>>> pending = new();
		managementApi.ListUsersAsync(Arg.Any<CancellationToken>()).Returns(pending.Task);
		UsersListModel sut = Model(managementApi);
		Task load = sut.LoadAsync(s_admin, _page.Token);

		// Act
		await _page.CancelAsync();
		await load;

		// Assert
		sut.IsLoading.Should().BeTrue();
		sut.ErrorMessage.Should().BeNull();
		pending.SetResult(Result.Ok<IReadOnlyList<UserSummary>>([]));
	}

	public static TheoryData<Result<IReadOnlyList<UserSummary>>> LateLoadResults =>
	[
		Result.Ok<IReadOnlyList<UserSummary>>([s_grace]),
		Result.Fail<IReadOnlyList<UserSummary>>(ManagementApiErrors.RateLimited, BoundaryText),
	];

	// The load is shared with other Admins, so it can finish after access ended; its result doesn't replace the
	// access-lost message.
	[Theory]
	[MemberData(nameof(LateLoadResults))]
	public async Task AccessChanged_LostWhileLoading_KeepsTheAccessLostMessageWhateverTheLoadReturns(
		Result<IReadOnlyList<UserSummary>> lateResult)
	{
		// Arrange
		IManagementApi managementApi = Forwarding(_tenant);
		TaskCompletionSource<Result<IReadOnlyList<UserSummary>>> pending = new();
		managementApi.ListUsersAsync(Arg.Any<CancellationToken>()).Returns(pending.Task);
		UsersListModel sut = Model(managementApi);
		Task load = sut.LoadAsync(s_admin, _page.Token);

		// Act
		bool lost = sut.AccessChanged(s_signedOut);
		pending.SetResult(lateResult);
		await load;

		// Assert
		lost.Should().BeTrue();
		sut.Users.Should().BeNull();
		sut.ErrorMessage.Should().Be(UsersListModel.AdminAccessLostMessage);
	}

	[Theory]
	[MemberData(nameof(NotAdmins))]
	public async Task AccessChanged_NoLongerAnAdmin_DropsTheLoadedUsers(ClaimsPrincipal principal)
	{
		// Arrange
		UsersListModel sut = Model(_tenant);
		await sut.LoadAsync(s_admin, _page.Token);

		// Act
		bool lost = sut.AccessChanged(principal);

		// Assert
		lost.Should().BeTrue();
		sut.AccessLost.Should().BeTrue();
		sut.Users.Should().BeNull();
		sut.ErrorMessage.Should().Be(UsersListModel.AdminAccessLostMessage);
	}

	[Fact]
	public async Task AccessChanged_StillAnAdmin_KeepsTheUsers()
	{
		// Arrange
		UsersListModel sut = Model(_tenant);
		await sut.LoadAsync(s_admin, _page.Token);

		// Act
		bool lost = sut.AccessChanged(s_admin);

		// Assert
		lost.Should().BeFalse();
		sut.Users.Should().HaveCount(2);
		sut.ErrorMessage.Should().BeNull();
	}

	[Fact]
	public async Task AccessChanged_AdminAgainAfterLosingAccess_StaysLost()
	{
		// Arrange
		UsersListModel sut = Model(_tenant);
		await sut.LoadAsync(s_admin, _page.Token);
		sut.AccessChanged(s_signedOut);

		// Act
		bool lost = sut.AccessChanged(s_admin);

		// Assert
		lost.Should().BeTrue();
		sut.Users.Should().BeNull();
	}

	[Fact]
	public async Task ChangeRoleAsync_Assign_ChangesTheTenantAndLoadsTheListAgain()
	{
		// Arrange
		UsersListModel sut = Model(_tenant);
		await sut.LoadAsync(s_admin, _page.Token);

		// Act
		await sut.ChangeRoleAsync(Grace(sut), s_editor, _page.Token);

		// Assert
		Grace(sut).Roles.Should().Equal("Editor");
		sut.Changing.Should().BeFalse();
		sut.ChangedUserId.Should().Be(s_grace.Id);
		sut.ChangeError.Should().BeNull();
		sut.ReloadFailed.Should().BeFalse();
	}

	[Fact]
	public async Task ChangeRoleAsync_HeldRole_RemovesIt()
	{
		// Arrange
		_tenant.AddMember(s_editor.Id, s_grace.Id);
		UsersListModel sut = Model(_tenant);
		await sut.LoadAsync(s_admin, _page.Token);

		// Act
		await sut.ChangeRoleAsync(Grace(sut), s_editor, _page.Token);

		// Assert
		Grace(sut).Roles.Should().BeEmpty();
		_tenant.Memberships.Should().NotContain(new Membership(s_editor.Id, s_grace.Id));
	}

	[Theory]
	[InlineData(ManagementApiErrors.UserNotFound, ManagementApiErrors.UserNotFoundMessage)]
	[InlineData(ManagementApiErrors.RoleNotFound, ManagementApiErrors.RoleNotFoundMessage)]
	[InlineData(ManagementApiErrors.RateLimited, ManagementApiErrors.RateLimitedMessage)]
	[InlineData(ManagementApiErrors.Forbidden, ManagementApiErrors.ForbiddenMessage)]
	[InlineData(ManagementApiErrors.Unavailable, ManagementApiErrors.UnavailableMessage)]
	[InlineData(RoleChangeErrors.OwnAdminRemoval, RoleChangeErrors.OwnAdminRemovalMessage)]
	[InlineData(RoleChangeErrors.LastAdminRemoval, RoleChangeErrors.LastAdminRemovalMessage)]
	[InlineData(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage)]
	[InlineData(RoleChangeErrors.UserIdRequired, RoleChangeErrors.UserIdRequiredMessage)]
	[InlineData(RoleChangeErrors.RoleIdRequired, RoleChangeErrors.RoleIdRequiredMessage)]
	[InlineData("Auth0.Unexpected", UsersListModel.GenericChangeFailureMessage)]
	public async Task ChangeRoleAsync_ChangeFails_KeepsTheListAndShowsTheCodeWithItsFixedMessage(string code,
		string expected)
	{
		// Arrange
		IManagementApi managementApi = Forwarding(_tenant);
		managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Fail(code, BoundaryText));
		UsersListModel sut = Model(managementApi);
		await sut.LoadAsync(s_admin, _page.Token);

		// Act
		await sut.ChangeRoleAsync(Grace(sut), s_editor, _page.Token);

		// Assert
		sut.ChangeError.Should().Be(new ResultError(code, expected));
		sut.ChangedUserId.Should().Be(s_grace.Id);
		sut.Users.Should().HaveCount(2);
		sut.Changing.Should().BeFalse();
	}

	[Fact]
	public async Task ChangeRoleAsync_ReloadFails_KeepsTheListItShowedAndFlagsTheReload()
	{
		// Arrange
		UsersListModel sut = Model(_tenant);
		await sut.LoadAsync(s_admin, _page.Token);
		_tenant.Fail(ManagementApiCall.ListUsers, ManagementApiErrors.Unavailable);

		// Act
		await sut.ChangeRoleAsync(Grace(sut), s_editor, _page.Token);

		// Assert
		sut.ReloadFailed.Should().BeTrue();
		sut.ChangeError.Should().BeNull();
		sut.ErrorMessage.Should().BeNull();
		Grace(sut).Roles.Should().BeEmpty();
	}

	[Fact]
	public async Task ChangeRoleAsync_NextChangeSucceeds_ClearsTheLastChangesAlert()
	{
		// Arrange
		UsersListModel sut = Model(_tenant);
		await sut.LoadAsync(s_admin, _page.Token);
		_tenant.FailOnce(ManagementApiCall.AssignRole, ManagementApiErrors.Unavailable);
		await sut.ChangeRoleAsync(Grace(sut), s_editor, _page.Token);

		// Act
		await sut.ChangeRoleAsync(Grace(sut), s_editor, _page.Token);

		// Assert
		sut.ChangeError.Should().BeNull();
		sut.ReloadFailed.Should().BeFalse();
		Grace(sut).Roles.Should().Equal("Editor");
	}

	[Fact]
	public async Task ChangeRoleAsync_OwnAdminRole_IsDisabledAndChangesNothing()
	{
		// Arrange
		UsersListModel sut = Model(_tenant);
		await sut.LoadAsync(s_admin, _page.Token);
		UserWithRoles ada = sut.Users!.Single(user => user.Id == s_ada.Id);

		// Act
		await sut.ChangeRoleAsync(ada, s_adminRole, _page.Token);

		// Assert
		sut.IsDisabled(ada, s_adminRole).Should().BeTrue();
		sut.ChangedUserId.Should().BeNull();
		_tenant.Calls.Should().NotContain(call =>
			call.Call == ManagementApiCall.RemoveRole || call.Call == ManagementApiCall.AssignRole);
	}

	[Fact]
	public async Task IsDisabled_AnotherUsersAdminRoleOrAnAssign_IsFalse()
	{
		// Arrange
		UsersListModel sut = Model(_tenant);
		await sut.LoadAsync(s_admin, _page.Token);
		UserWithRoles ada = sut.Users!.Single(user => user.Id == s_ada.Id);

		// Act
		bool[] disabled = [sut.IsDisabled(Grace(sut), s_adminRole), sut.IsDisabled(ada, s_editor)];

		// Assert
		disabled.Should().OnlyContain(isDisabled => !isDisabled);
	}

	[Fact]
	public async Task ChangeRoleAsync_WhileAChangeRuns_DisablesEveryButtonAndIgnoresTheSecond()
	{
		// Arrange
		IManagementApi managementApi = Forwarding(_tenant);
		TaskCompletionSource<Result> pending = new();
		managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(pending.Task);
		UsersListModel sut = Model(managementApi);
		await sut.LoadAsync(s_admin, _page.Token);
		UserWithRoles grace = Grace(sut);
		Task first = sut.ChangeRoleAsync(grace, s_editor, _page.Token);

		// Act
		await sut.ChangeRoleAsync(grace, s_adminRole, _page.Token);

		// Assert
		sut.Changing.Should().BeTrue();
		sut.IsDisabled(grace, s_adminRole).Should().BeTrue();
		await managementApi.Received(1).AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(),
			Arg.Any<CancellationToken>());
		pending.SetResult(Result.Ok());
		await first;
		sut.Changing.Should().BeFalse();
	}

	[Fact]
	public async Task ChangeRoleAsync_PageLeftWhileChanging_LeavesTheStateAsItWas()
	{
		// Arrange
		IManagementApi managementApi = Forwarding(_tenant);
		TaskCompletionSource<Result> pending = new();
		managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(pending.Task);
		UsersListModel sut = Model(managementApi);
		await sut.LoadAsync(s_admin, _page.Token);
		Task change = sut.ChangeRoleAsync(Grace(sut), s_editor, _page.Token);

		// Act
		await _page.CancelAsync();
		pending.SetResult(Result.Fail(ManagementApiErrors.Unavailable, BoundaryText));
		await change;

		// Assert
		sut.ChangeError.Should().BeNull();
		await managementApi.Received(1).ListUsersAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task ChangeRoleAsync_AccessLostWhileChanging_DoesNotLoadAgain()
	{
		// Arrange
		IManagementApi managementApi = Forwarding(_tenant);
		TaskCompletionSource<Result> pending = new();
		managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(pending.Task);
		UsersListModel sut = Model(managementApi);
		await sut.LoadAsync(s_admin, _page.Token);
		Task change = sut.ChangeRoleAsync(Grace(sut), s_editor, _page.Token);

		// Act
		sut.AccessChanged(s_signedOut);
		pending.SetResult(Result.Ok());
		await change;

		// Assert
		sut.Users.Should().BeNull();
		sut.ErrorMessage.Should().Be(UsersListModel.AdminAccessLostMessage);
		sut.Changing.Should().BeFalse();
		await managementApi.Received(1).ListUsersAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task ChangeRoleAsync_AfterAccessLost_ChangesNothing()
	{
		// Arrange
		UsersListModel sut = Model(_tenant);
		await sut.LoadAsync(s_admin, _page.Token);
		UserWithRoles grace = Grace(sut);
		sut.AccessChanged(s_signedOut);

		// Act
		await sut.ChangeRoleAsync(grace, s_editor, _page.Token);

		// Assert
		sut.ChangedUserId.Should().BeNull();
		_tenant.Memberships.Should().NotContain(new Membership(s_editor.Id, s_grace.Id));
	}

	[Theory]
	[InlineData("Editor", true)]
	[InlineData("editor", false)]
	[InlineData("Viewer", false)]
	public void Holds_RoleName_MatchesTheUsersRolesExactly(string heldName, bool expected)
	{
		// Arrange
		UserWithRoles user = new(s_grace.Id, s_grace.Name, s_grace.Email, [heldName]);

		// Act
		bool holds = UsersListModel.Holds(user, s_editor);

		// Assert
		holds.Should().Be(expected);
	}

	private static UserWithRoles Grace(UsersListModel model) =>
		model.Users!.Single(user => user.Id == s_grace.Id);

	// A stub that answers every call from the Tenant until a test overrides one.
	private static IManagementApi Forwarding(InMemoryTenant tenant)
	{
		IManagementApi managementApi = Substitute.For<IManagementApi>();
		managementApi.ListUsersAsync(Arg.Any<CancellationToken>())
			.Returns(call => tenant.ListUsersAsync(call.Arg<CancellationToken>()));
		managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns(call => tenant.ListRolesAsync(call.Arg<CancellationToken>()));
		managementApi.ListRoleMembersAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(call => tenant.ListRoleMembersAsync(call.Arg<string>(), call.Arg<CancellationToken>()));
		managementApi.ListUserRolesAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(call => tenant.ListUserRolesAsync(call.Arg<string>(), call.Arg<CancellationToken>()));
		managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(call => tenant.AssignRoleAsync(call.ArgAt<string>(0), call.ArgAt<string>(1),
				call.Arg<CancellationToken>()));
		managementApi.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(call => tenant.RemoveRoleAsync(call.ArgAt<string>(0), call.ArgAt<string>(1),
				call.Arg<CancellationToken>()));

		return managementApi;
	}

	// The model as the page gets it: the app's registration, over the given Management API.
	private UsersListModel Model(IManagementApi managementApi)
	{
		ServiceCollection services = new();
		services.AddLogging();
		services.AddSingleton(managementApi);
		services.AddUsersPage();
		_provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

		_scope = _provider.CreateScope();

		return _scope.ServiceProvider.GetRequiredService<UsersListModel>();
	}
}
