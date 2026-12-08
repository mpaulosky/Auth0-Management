// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     GetUsersHandlerTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Unit
// =============================================

using Domain.Abstractions;

using Microsoft.Extensions.Logging.Abstractions;

using UI.Components.Features.Users;

using TestContext = Xunit.TestContext;

namespace UI.Tests.Unit.Components.Features.Users;

public class GetUsersHandlerTests
{
	private const string Auth0Message = "a failure message from the boundary";

	private readonly IManagementApi _managementApi = Substitute.For<IManagementApi>();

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
		SetUsers(ada, grace, alan);
		SetRoles(new RoleSummary("rol_viewer", "Viewer"), new RoleSummary("rol_admin", "Admin"),
			new RoleSummary("rol_editor", "Editor"));
		SetMembers("rol_viewer", ada, grace);
		SetMembers("rol_admin", ada);
		SetMembers("rol_editor", ada);

		// Act
		Result<UsersAndRoles> result = await CreateHandler()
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
		SetUsers(ada);
		SetRoles(new RoleSummary("rol_beta", "beta"), new RoleSummary("rol_alpha", "Alpha"),
			new RoleSummary("rol_zeta", "Zeta"));
		SetMembers("rol_beta", ada);
		SetMembers("rol_alpha", ada);
		SetMembers("rol_zeta", ada);

		// Act
		Result<UsersAndRoles> result = await CreateHandler()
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
		SetUsers(users);
		SetRoles(new RoleSummary("rol_a", "A"), new RoleSummary("rol_b", "B"), new RoleSummary("rol_c", "C"));
		SetMembers("rol_a", users);
		SetMembers("rol_b", users[0]);
		SetMembers("rol_c");

		// Act
		Result<UsersAndRoles> result = await CreateHandler()
			.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		await _managementApi.Received(1).ListUsersAsync(Arg.Any<CancellationToken>());
		await _managementApi.Received(1).ListRolesAsync(Arg.Any<CancellationToken>());
		await _managementApi.Received(3).ListRoleMembersAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
		await _managementApi.Received(1).ListRoleMembersAsync("rol_a", Arg.Any<CancellationToken>());
		await _managementApi.Received(1).ListRoleMembersAsync("rol_b", Arg.Any<CancellationToken>());
		await _managementApi.Received(1).ListRoleMembersAsync("rol_c", Arg.Any<CancellationToken>());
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
		SetUsers(ada);
		SetRoles(new RoleSummary("rol_beta", "beta"), new RoleSummary("rol_zeta", "Zeta"),
			new RoleSummary("rol_alpha", "Alpha"), new RoleSummary("rol_unused", "Unused"));
		SetMembers("rol_beta", ada);
		SetMembers("rol_zeta", ada);
		SetMembers("rol_alpha", ada);
		SetMembers("rol_unused");

		// Act
		Result<UsersAndRoles> result = await CreateHandler()
			.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		result.Value!.Roles.Should().Equal(
			new RoleSummary("rol_alpha", "Alpha"),
			new RoleSummary("rol_unused", "Unused"),
			new RoleSummary("rol_zeta", "Zeta"),
			new RoleSummary("rol_beta", "beta"));
		await _managementApi.Received(1).ListRolesAsync(Arg.Any<CancellationToken>());
	}

	[Theory]
	[MemberData(nameof(BoundaryFailures))]
	public async Task HandleAsync_BoundaryCallFails_ReturnsThatFailure(string failingCall, string code)
	{
		// Arrange
		UserSummary ada = new("auth0|ada", "Ada Lovelace", "ada@example.com");
		SetUsers(ada);
		SetRoles(new RoleSummary("rol_admin", "Admin"), new RoleSummary("rol_editor", "Editor"));
		SetMembers("rol_admin", ada);
		SetMembers("rol_editor", ada);
		switch (failingCall)
		{
			case "users":
				_managementApi.ListUsersAsync(Arg.Any<CancellationToken>())
					.Returns(Result.Fail<IReadOnlyList<UserSummary>>(code, Auth0Message));
				break;
			case "roles":
				_managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
					.Returns(Result.Fail<IReadOnlyList<RoleSummary>>(code, Auth0Message));
				break;
			default:
				_managementApi.ListRoleMembersAsync("rol_editor", Arg.Any<CancellationToken>())
					.Returns(Result.Fail<IReadOnlyList<UserSummary>>(code, Auth0Message));
				break;
		}

		// Act
		Result<UsersAndRoles> result = await CreateHandler()
			.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Value.Should().BeNull();
		result.Error.Should().Be(new ResultError(code, Auth0Message));
	}

	[Fact]
	public async Task HandleAsync_RepeatedWithinCacheTime_CallsManagementApiOnce()
	{
		// Arrange
		UserSummary ada = new("auth0|ada", "Ada Lovelace", "ada@example.com");
		SetUsers(ada);
		SetRoles(new RoleSummary("rol_admin", "Admin"));
		SetMembers("rol_admin", ada);
		DateTimeOffset now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
		SettableTimeProvider timeProvider = new(now);
		GetUsersHandler handler = CreateHandler(new UsersAndRolesCache(timeProvider, NullLogger<UsersAndRolesCache>.Instance));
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
		await _managementApi.Received(1).ListUsersAsync(Arg.Any<CancellationToken>());
		await _managementApi.Received(1).ListRolesAsync(Arg.Any<CancellationToken>());
		await _managementApi.Received(1).ListRoleMembersAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	private GetUsersHandler CreateHandler()
	{
		return new GetUsersHandler(_managementApi);
	}

	private GetUsersHandler CreateHandler(UsersAndRolesCache usersCache)
	{
		return new GetUsersHandler(_managementApi, usersCache);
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
