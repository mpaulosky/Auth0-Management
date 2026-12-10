// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersCacheTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using UI.Components.Features.Users;
using UI.InMemory;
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
		InMemoryTenant tenant = new InMemoryTenant()
			.AddUser(new UserSummary(CallerId, "The Caller", "caller@example.com"))
			.AddRole(new RoleSummary(AdminRoleId, ApplicationConstants.AdminRole))
			.AddMember(AdminRoleId, CallerId);
		await using WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
			builder.ConfigureTestServices(services => services.AddSingleton<IManagementApi>(tenant)));
		await using (AsyncServiceScope warming = factory.Services.CreateAsyncScope())
		{
			GetUsersHandler getUsers = warming.ServiceProvider.GetRequiredService<GetUsersHandler>();
			await getUsers.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);
			Result<UsersAndRoles> cached =
				await getUsers.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);
			cached.Value!.Users.Should().ContainSingle() // A cached result is always a successful one.
				.Which.Roles.Should().Equal([ApplicationConstants.AdminRole], "the cache still lists the caller as an Admin");
		}

		tenant.Calls.Count(call => call.Call == ManagementApiCall.ListUsers).Should()
			.Be(1, "the second read came from the warm cache");
		// In the Tenant only, so the warm cache still lists the caller as an Admin.
		tenant.RemoveMember(AdminRoleId, CallerId);
		ClaimsPrincipal caller = new(new ClaimsIdentity(
			[new Claim(ClaimTypes.NameIdentifier, CallerId), new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole)],
			"Test"));
		await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();

		// Act
		object outcome = check switch
		{
			"revalidation" => await scope.ServiceProvider.GetRequiredService<AdminAccess>()
				.CheckSessionAsync(caller, cookie: null, TestContext.Current.CancellationToken),
			"assign" => await scope.ServiceProvider.GetRequiredService<ChangeRoleHandler>()
				.HandleAsync(new ChangeRoleCommand("auth0|other", AdminRoleId, RoleChange.Assign), caller,
					TestContext.Current.CancellationToken),
			_ => await scope.ServiceProvider.GetRequiredService<ChangeRoleHandler>()
				.HandleAsync(new ChangeRoleCommand("auth0|other", AdminRoleId, RoleChange.Remove), caller,
					TestContext.Current.CancellationToken),
		};

		// Assert
		tenant.Calls.Should().ContainSingle(call =>
			call.Call == ManagementApiCall.ListUserRoles && call.UserId == CallerId);
		tenant.Calls.Should().NotContain(call =>
			call.Call == ManagementApiCall.AssignRole || call.Call == ManagementApiCall.RemoveRole);
		if (outcome is Result result)
		{
			result.Error.Should().Be(
				new ResultError(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage));
		}
		else
		{
			outcome.Should().Be(AdminSessionVerdict.Ended);
		}
	}
}
