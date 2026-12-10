// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     GetUsersHandlerTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using Domain.Abstractions;

using Microsoft.Extensions.Logging.Abstractions;

using UI.Components.Features.Users;
using UI.InMemory;

using TestContext = Xunit.TestContext;

namespace UI.Tests.Unit.Components.Features.Users;

public class GetUsersHandlerTests
{
	private readonly IManagementApi _managementApi = Substitute.For<IManagementApi>();
	private readonly InMemoryTenant _tenant = new();

	public static TheoryData<string, string> BoundaryFailures
	{
		get
		{
			TheoryData<string, string> data = [];
			foreach (string call in new[] { "users", "roles", "members" })
			{
				data.Add(call, ManagementApiErrors.RateLimited);
				data.Add(call, ManagementApiErrors.Forbidden);
				data.Add(call, ManagementApiErrors.Unavailable);
			}

			data.Add("members", ManagementApiErrors.RoleNotFound);

			return data;
		}
	}

	[Fact]
	public async Task HandleAsync_UsersAndRoleMembers_ReturnsEachUserWithTheirRoleNames()
	{
		// Arrange
		UserSummary ada = new("auth0|ada", "Ada Lovelace", "ada@example.com");
		UserSummary grace = new("auth0|grace", "Grace Hopper", "grace@example.com");
		UserSummary alan = new("auth0|alan", null, null);
		_tenant.AddUser(ada).AddUser(grace).AddUser(alan)
			.AddRole(new RoleSummary("rol_viewer", "Viewer")).AddRole(new RoleSummary("rol_admin", "Admin"))
			.AddRole(new RoleSummary("rol_editor", "Editor"))
			.AddMember("rol_viewer", ada.Id).AddMember("rol_viewer", grace.Id)
			.AddMember("rol_admin", ada.Id)
			.AddMember("rol_editor", ada.Id);

		// Act
		Result<UsersAndRoles> result = await CreateHandler(_tenant)
			.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		result.Value.Should().NotBeNull();
		IReadOnlyList<UserWithRoles> users = result.Value!.Users;
		users.Should().HaveCount(3);
		users[0].Should().BeEquivalentTo(
			new UserWithRoles("auth0|ada", "Ada Lovelace", "ada@example.com", ["Admin", "Editor", "Viewer"]),
			options => options.WithStrictOrdering());
		users[1].Should().BeEquivalentTo(
			new UserWithRoles("auth0|grace", "Grace Hopper", "grace@example.com", ["Viewer"]),
			options => options.WithStrictOrdering());
		users[2].Should().BeEquivalentTo(new UserWithRoles("auth0|alan", null, null, []));
		users[2].Roles.Should().BeEmpty();
	}

	// Ordinal order puts every upper-case letter before every lower-case one, so "Zeta" comes before "beta"; culture-
	// sensitive and case-insensitive order would both put "beta" second.
	[Fact]
	public async Task HandleAsync_RoleNamesDifferOnlyInOrdinalOrder_ListsRoleNamesOrdinally()
	{
		// Arrange
		UserSummary ada = new("auth0|ada", "Ada Lovelace", "ada@example.com");
		_tenant.AddUser(ada)
			.AddRole(new RoleSummary("rol_beta", "beta")).AddRole(new RoleSummary("rol_alpha", "Alpha"))
			.AddRole(new RoleSummary("rol_zeta", "Zeta"))
			.AddMember("rol_beta", ada.Id)
			.AddMember("rol_alpha", ada.Id)
			.AddMember("rol_zeta", ada.Id);

		// Act
		Result<UsersAndRoles> result = await CreateHandler(_tenant)
			.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		result.Value!.Users.Should().ContainSingle()
			.Which.Roles.Should().Equal(["Alpha", "Zeta", "beta"]);
	}

	[Fact]
	public async Task HandleAsync_ManyUsersFewRoles_ListsMembersOncePerRole()
	{
		// Arrange
		UserSummary[] users =
			[.. Enumerable.Range(1, 10).Select(i => new UserSummary($"auth0|{i}", $"User {i}", $"user{i}@example.com"))];
		foreach (UserSummary user in users)
		{
			_tenant.AddUser(user);
		}

		_tenant.AddRole(new RoleSummary("rol_a", "A")).AddRole(new RoleSummary("rol_b", "B"))
			.AddRole(new RoleSummary("rol_c", "C"));
		foreach (UserSummary user in users)
		{
			_tenant.AddMember("rol_a", user.Id);
		}

		_tenant.AddMember("rol_b", users[0].Id);

		// Act
		Result<UsersAndRoles> result = await CreateHandler(_tenant)
			.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		_tenant.Calls.Should().BeEquivalentTo(
		[
			new RecordedCall(ManagementApiCall.ListUsers),
			new RecordedCall(ManagementApiCall.ListRoles),
			new RecordedCall(ManagementApiCall.ListRoleMembers, RoleId: "rol_a"),
			new RecordedCall(ManagementApiCall.ListRoleMembers, RoleId: "rol_b"),
			new RecordedCall(ManagementApiCall.ListRoleMembers, RoleId: "rol_c"),
		]);
	}

	[Fact]
	public async Task HandleAsync_RoleMemberMissingFromUsers_IgnoresThatMember()
	{
		// Arrange
		UserSummary ada = new("auth0|ada", "Ada Lovelace", "ada@example.com");
		UserSummary pastTheLimit = new("auth0|past-the-limit", "Past The Limit", "past@example.com");
		SetUsers(ada);
		SetRoles(new RoleSummary("rol_admin", "Admin"));
		SetMembers("rol_admin", ada, pastTheLimit);

		// Act
		Result<UsersAndRoles> result = await CreateHandler()
			.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		result.Value!.Users.Should().ContainSingle()
			.Which.Should().BeEquivalentTo(new UserWithRoles("auth0|ada", "Ada Lovelace", "ada@example.com", ["Admin"]));
	}

	// Ordinal order puts "Zeta" before "beta"; the Role with no members is listed all the same.
	[Fact]
	public async Task HandleAsync_TenantHasRoles_ReturnsEveryRoleOrderedByName()
	{
		// Arrange
		UserSummary ada = new("auth0|ada", "Ada Lovelace", "ada@example.com");
		_tenant.AddUser(ada)
			.AddRole(new RoleSummary("rol_beta", "beta")).AddRole(new RoleSummary("rol_zeta", "Zeta"))
			.AddRole(new RoleSummary("rol_alpha", "Alpha")).AddRole(new RoleSummary("rol_unused", "Unused"))
			.AddMember("rol_beta", ada.Id)
			.AddMember("rol_zeta", ada.Id)
			.AddMember("rol_alpha", ada.Id);

		// Act
		Result<UsersAndRoles> result = await CreateHandler(_tenant)
			.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		result.Value!.Roles.Should().Equal(
			new RoleSummary("rol_alpha", "Alpha"),
			new RoleSummary("rol_unused", "Unused"),
			new RoleSummary("rol_zeta", "Zeta"),
			new RoleSummary("rol_beta", "beta"));
	}

	[Theory]
	[MemberData(nameof(BoundaryFailures))]
	public async Task HandleAsync_BoundaryCallFails_ReturnsThatFailure(string failingCall, string code)
	{
		// Arrange
		UserSummary ada = new("auth0|ada", "Ada Lovelace", "ada@example.com");
		_tenant.AddUser(ada)
			.AddRole(new RoleSummary("rol_admin", "Admin")).AddRole(new RoleSummary("rol_editor", "Editor"))
			.AddMember("rol_admin", ada.Id)
			.AddMember("rol_editor", ada.Id);
		_tenant.Fail(failingCall switch
		{
			"users" => ManagementApiCall.ListUsers,
			"roles" => ManagementApiCall.ListRoles,
			_ => ManagementApiCall.ListRoleMembers,
		}, code);

		// Act
		Result<UsersAndRoles> result = await CreateHandler(_tenant)
			.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Value.Should().BeNull();
		result.Error.Should().Be(ManagementApiErrors.For(code));
	}

	[Fact]
	public async Task HandleAsync_RepeatedWithinCacheTime_CallsManagementApiOnce()
	{
		// Arrange
		UserSummary ada = new("auth0|ada", "Ada Lovelace", "ada@example.com");
		_tenant.AddUser(ada)
			.AddRole(new RoleSummary("rol_admin", "Admin"))
			.AddMember("rol_admin", ada.Id);
		DateTimeOffset now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
		SettableTimeProvider timeProvider = new(now);
		GetUsersHandler handler = new(
			new UsersAndRolesCache(_tenant, timeProvider, NullLogger<UsersAndRolesCache>.Instance));
		Result<UsersAndRoles> first =
			await handler.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);
		timeProvider.Advance(UsersAndRolesCache.Duration - TimeSpan.FromMilliseconds(1));

		// Act
		Result<UsersAndRoles> second =
			await handler.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);

		// Assert
		second.Success.Should().BeTrue();
		second.Value.Should().BeEquivalentTo(first.Value);
		second.Value!.Users.Should().ContainSingle()
			.Which.Should().BeEquivalentTo(new UserWithRoles("auth0|ada", "Ada Lovelace", "ada@example.com", ["Admin"]));
		_tenant.Calls.Should().BeEquivalentTo(
		[
			new RecordedCall(ManagementApiCall.ListUsers),
			new RecordedCall(ManagementApiCall.ListRoles),
			new RecordedCall(ManagementApiCall.ListRoleMembers, RoleId: "rol_admin"),
		]);
	}

	private GetUsersHandler CreateHandler()
	{
		return CreateHandler(_managementApi);
	}

	private static GetUsersHandler CreateHandler(IManagementApi managementApi)
	{
		return new GetUsersHandler(
			new UsersAndRolesCache(managementApi, TimeProvider.System, NullLogger<UsersAndRolesCache>.Instance));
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
