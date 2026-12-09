// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersCacheTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Integration
// =============================================

using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using UI.Components.Features.Users;
using UI.Tests.Integration.Fixtures;

namespace UI.Tests.Integration.Components.Features.Users;

public class UsersCacheTests : IClassFixture<UiWebApplicationFactory>
{
	private const string CallerId = "auth0|caller";
	private const string AdminRoleId = "rol_admin";

	private readonly UiWebApplicationFactory _factory;

	public UsersCacheTests(UiWebApplicationFactory factory)
	{
		ArgumentNullException.ThrowIfNull(factory);

		_factory = factory;
	}

	// The warm cache still lists the caller as an Admin, but the Tenant has since removed the Role: each check must
	// ask the Tenant, not the cache.
	[Theory]
	[InlineData("revalidation")]
	[InlineData("assign")]
	[InlineData("remove")]
	public async Task AdminCheck_UsersCacheWarm_ReadsTenant(string check)
	{
		// Arrange
		RecordingManagementApi managementApi = new();
		await using WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
			builder.ConfigureTestServices(services => services.AddSingleton<IManagementApi>(managementApi)));
		await using (AsyncServiceScope warming = factory.Services.CreateAsyncScope())
		{
			GetUsersHandler getUsers = warming.ServiceProvider.GetRequiredService<GetUsersHandler>();
			await getUsers.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);
			Result<UsersAndRoles> cached =
				await getUsers.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);
			cached.Value!.Users.Should().ContainSingle() // A cached result is always a successful one.
				.Which.Roles.Should().Equal([ApplicationConstants.AdminRole], "the cache still lists the caller as an Admin");
		}

		managementApi.UsersLoads.Should().Be(1, "the second read came from the warm cache");
		ClaimsPrincipal caller = new(new ClaimsIdentity(
			[new Claim(ClaimTypes.NameIdentifier, CallerId), new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole)],
			"Test"));
		await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();

		// Act
		object outcome = check switch
		{
			"revalidation" => await scope.ServiceProvider.GetRequiredService<AdminAccess>()
				.IsStillValidAsync(caller, TestContext.Current.CancellationToken),
			"assign" => await scope.ServiceProvider.GetRequiredService<ChangeRoleHandler>()
				.HandleAsync(new ChangeRoleCommand("auth0|other", AdminRoleId, RoleChange.Assign), caller,
					TestContext.Current.CancellationToken),
			_ => await scope.ServiceProvider.GetRequiredService<ChangeRoleHandler>()
				.HandleAsync(new ChangeRoleCommand("auth0|other", AdminRoleId, RoleChange.Remove), caller,
					TestContext.Current.CancellationToken),
		};

		// Assert
		managementApi.CallerRoleLookups.Should().Be(1);
		managementApi.RoleChanges.Should().Be(0);
		if (outcome is Result result)
		{
			result.Error.Should().Be(
				new ResultError(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage));
		}
		else
		{
			outcome.Should().Be(false);
		}
	}

	// This project has no mocking library, so the substitute is written by hand: the Users list shows the caller in
	// the Admin Role, but the caller's own Roles in the Tenant no longer include it.
	private sealed class RecordingManagementApi : IManagementApi
	{
		private static readonly UserSummary s_caller = new(CallerId, "The Caller", "caller@example.com");

		private int _usersLoads;

		private int _callerRoleLookups;

		private int _roleChanges;

		public int UsersLoads => Volatile.Read(ref _usersLoads);

		public int CallerRoleLookups => Volatile.Read(ref _callerRoleLookups);

		public int RoleChanges => Volatile.Read(ref _roleChanges);

		public Task<Result<IReadOnlyList<UserSummary>>> ListUsersAsync(CancellationToken cancellationToken)
		{
			Interlocked.Increment(ref _usersLoads);

			return Task.FromResult(Result.Ok<IReadOnlyList<UserSummary>>([s_caller]));
		}

		public Task<Result<IReadOnlyList<RoleSummary>>> ListRolesAsync(CancellationToken cancellationToken)
		{
			return Task.FromResult(Result.Ok<IReadOnlyList<RoleSummary>>(
				[new RoleSummary(AdminRoleId, ApplicationConstants.AdminRole)]));
		}

		public Task<Result<IReadOnlyList<UserSummary>>> ListRoleMembersAsync(string roleId,
			CancellationToken cancellationToken)
		{
			return Task.FromResult(Result.Ok<IReadOnlyList<UserSummary>>([s_caller]));
		}

		public Task<Result<IReadOnlyList<RoleSummary>>> ListUserRolesAsync(string userId,
			CancellationToken cancellationToken)
		{
			if (userId == CallerId)
			{
				Interlocked.Increment(ref _callerRoleLookups);
			}

			return Task.FromResult(Result.Ok<IReadOnlyList<RoleSummary>>([]));
		}

		public Task<Result> AssignRoleAsync(string userId, string roleId, CancellationToken cancellationToken)
		{
			Interlocked.Increment(ref _roleChanges);

			return Task.FromResult(Result.Ok());
		}

		public Task<Result> RemoveRoleAsync(string userId, string roleId, CancellationToken cancellationToken)
		{
			Interlocked.Increment(ref _roleChanges);

			return Task.FromResult(Result.Ok());
		}
	}
}
