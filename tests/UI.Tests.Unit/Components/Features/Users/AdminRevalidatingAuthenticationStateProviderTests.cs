// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminRevalidatingAuthenticationStateProviderTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using UI.Components.Features.Users;
using UI.InMemory;

using TestContext = Xunit.TestContext;

namespace UI.Tests.Unit.Components.Features.Users;

// The base class's loop waits with Task.Delay and takes no TimeProvider, so this runs one revalidation with a 1 ms
// interval (an interval the options validation wouldn't allow at startup) and waits on the state change it causes,
// not on the clock.
public class AdminRevalidatingAuthenticationStateProviderTests
{
	private const string AdminId = "auth0|ada";

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task SetAuthenticationState_AdminRevalidated_StaysAuthenticatedOnlyWhileStillAdmin(bool stillMember)
	{
		// Arrange
		InMemoryTenant tenant = Tenant(stillMember);

		// A valid state raises no event, so a second check is what shows the first one kept the state.
		TaskCompletionSource secondCheck = new(TaskCreationOptions.RunContinuationsAsynchronously);
		IManagementApi managementApi = SignalingSecondCheck(tenant, secondCheck);
		ServiceCollection services = new();
		services.AddLogging();
		services.AddSingleton(managementApi);
		services.AddSingleton(new AdminRemovals(TimeProvider.System));
		services.AddScoped<AdminAccess>();
		await using ServiceProvider serviceProvider = services.BuildServiceProvider();
		using AdminRevalidatingAuthenticationStateProvider provider = new(NullLoggerFactory.Instance,
			serviceProvider.GetRequiredService<IServiceScopeFactory>(),
			Options.Create(new AdminRevalidationOptions { Interval = TimeSpan.FromMilliseconds(1) }));

		// SetAuthenticationState raises the event for the Admin too, so only a change to unauthenticated counts.
		TaskCompletionSource signedOut = new(TaskCreationOptions.RunContinuationsAsynchronously);
		provider.AuthenticationStateChanged += async state =>
		{
			if ((await state.ConfigureAwait(false)).User.Identity?.IsAuthenticated != true)
			{
				signedOut.TrySetResult();
			}
		};
		ClaimsPrincipal admin = new(new ClaimsIdentity(
			[new Claim(ClaimTypes.NameIdentifier, AdminId), new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole)],
			"Cookies"));

		// Act
		provider.SetAuthenticationState(Task.FromResult(new AuthenticationState(admin)));
		Task revalidated = stillMember ? secondCheck.Task : signedOut.Task;
		await revalidated.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

		// Assert
		AuthenticationState current = await provider.GetAuthenticationStateAsync();
		(current.User.Identity?.IsAuthenticated ?? false).Should().Be(stillMember);
		signedOut.Task.IsCompleted.Should().Be(!stillMember);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task SetAuthenticationState_AdminRevalidated_RemembersRemovalOnlyWhenNoLongerAdmin(bool stillMember)
	{
		// Arrange
		InMemoryTenant tenant = Tenant(stillMember);

		// The second check starts only after the first one has finished, so by then the first one's outcome is final.
		TaskCompletionSource secondCheck = new(TaskCreationOptions.RunContinuationsAsynchronously);
		IManagementApi managementApi = SignalingSecondCheck(tenant, secondCheck);
		ServiceCollection services = new();
		services.AddLogging();
		services.AddSingleton(managementApi);
		AdminRemovals removals = new(TimeProvider.System);
		services.AddSingleton(removals);
		services.AddScoped<AdminAccess>();
		await using ServiceProvider serviceProvider = services.BuildServiceProvider();
		using AdminRevalidatingAuthenticationStateProvider provider = new(NullLoggerFactory.Instance,
			serviceProvider.GetRequiredService<IServiceScopeFactory>(),
			Options.Create(new AdminRevalidationOptions { Interval = TimeSpan.FromMilliseconds(1) }));
		TaskCompletionSource signedOut = new(TaskCreationOptions.RunContinuationsAsynchronously);
		provider.AuthenticationStateChanged += async state =>
		{
			if ((await state.ConfigureAwait(false)).User.Identity?.IsAuthenticated != true)
			{
				signedOut.TrySetResult();
			}
		};
		ClaimsPrincipal admin = new(new ClaimsIdentity(
			[new Claim(ClaimTypes.NameIdentifier, AdminId), new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole)],
			"Cookies"));

		// Act
		provider.SetAuthenticationState(Task.FromResult(new AuthenticationState(admin)));
		Task revalidated = stillMember ? secondCheck.Task : signedOut.Task;
		await revalidated.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

		// Assert
		removals.Contains(AdminId).Should().Be(!stillMember);
	}

	// Ada holds the Admin Role while still a member, and no Role otherwise.
	private static InMemoryTenant Tenant(bool stillMember)
	{
		InMemoryTenant tenant = new InMemoryTenant()
			.AddUser(new UserSummary(AdminId, "Ada Lovelace", "ada@example.com"))
			.AddRole(new RoleSummary("rol_admin", ApplicationConstants.AdminRole));

		return stillMember ? tenant.AddMember("rol_admin", AdminId) : tenant;
	}

	// Only Ada's Role lookups pass through to the Tenant, which answers them, and only they count towards the second
	// check. Any other User's lookup gets NSubstitute's default and isn't counted.
	private static IManagementApi SignalingSecondCheck(InMemoryTenant tenant, TaskCompletionSource secondCheck)
	{
		int checks = 0;
		IManagementApi managementApi = Substitute.For<IManagementApi>();
		managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>()).Returns(call =>
		{
			if (Interlocked.Increment(ref checks) >= 2)
			{
				secondCheck.TrySetResult();
			}

			return tenant.ListUserRolesAsync(AdminId, call.ArgAt<CancellationToken>(1));
		});

		return managementApi;
	}
}
