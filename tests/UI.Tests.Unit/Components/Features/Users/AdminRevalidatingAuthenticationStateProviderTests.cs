// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminRevalidatingAuthenticationStateProviderTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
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

using TestContext = Xunit.TestContext;

namespace UI.Tests.Unit.Components.Features.Users;

// The base class's loop waits with Task.Delay and takes no TimeProvider, so this runs one revalidation with a 1 ms
// interval (an interval the options validation wouldn't allow at startup) and waits on the state change it causes,
// not on the clock.
public class AdminRevalidatingAuthenticationStateProviderTests
{
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task SetAuthenticationState_AdminRevalidated_StaysAuthenticatedOnlyWhileStillAdmin(bool stillMember)
	{
		// Arrange
		IManagementApi managementApi = Substitute.For<IManagementApi>();
		managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([new RoleSummary("rol_admin", ApplicationConstants.AdminRole)]));
		managementApi.ListRoleMembersAsync("rol_admin", Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>(
				stillMember ? [new UserSummary("auth0|ada", "Ada Lovelace", "ada@example.com")] : []));

		// A valid state raises no event, so a second check is what shows the first one kept the state.
		TaskCompletionSource secondCheck = new(TaskCreationOptions.RunContinuationsAsynchronously);
		int checks = 0;
		managementApi.When(api => api.ListRolesAsync(Arg.Any<CancellationToken>())).Do(_ =>
		{
			if (Interlocked.Increment(ref checks) >= 2)
			{
				secondCheck.TrySetResult();
			}
		});
		ServiceCollection services = new();
		services.AddLogging();
		services.AddSingleton(managementApi);
		services.AddScoped<AdminRevalidationHandler>();
		await using ServiceProvider serviceProvider = services.BuildServiceProvider();
		using AdminRevalidatingAuthenticationStateProvider provider = new(NullLoggerFactory.Instance,
			serviceProvider.GetRequiredService<IServiceScopeFactory>(),
			Options.Create(new AdminRevalidationOptions { Interval = TimeSpan.FromMilliseconds(1) }), new AdminRemovals());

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
			[new Claim(ClaimTypes.NameIdentifier, "auth0|ada"), new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole)],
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
		IManagementApi managementApi = Substitute.For<IManagementApi>();
		managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([new RoleSummary("rol_admin", ApplicationConstants.AdminRole)]));
		managementApi.ListRoleMembersAsync("rol_admin", Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>(
				stillMember ? [new UserSummary("auth0|ada", "Ada Lovelace", "ada@example.com")] : []));

		// The second check starts only after the first one has finished, so by then the first one's outcome is final.
		TaskCompletionSource secondCheck = new(TaskCreationOptions.RunContinuationsAsynchronously);
		int checks = 0;
		managementApi.When(api => api.ListRolesAsync(Arg.Any<CancellationToken>())).Do(_ =>
		{
			if (Interlocked.Increment(ref checks) >= 2)
			{
				secondCheck.TrySetResult();
			}
		});
		ServiceCollection services = new();
		services.AddLogging();
		services.AddSingleton(managementApi);
		services.AddScoped<AdminRevalidationHandler>();
		await using ServiceProvider serviceProvider = services.BuildServiceProvider();
		AdminRemovals removals = new();
		using AdminRevalidatingAuthenticationStateProvider provider = new(NullLoggerFactory.Instance,
			serviceProvider.GetRequiredService<IServiceScopeFactory>(),
			Options.Create(new AdminRevalidationOptions { Interval = TimeSpan.FromMilliseconds(1) }), removals);
		TaskCompletionSource signedOut = new(TaskCreationOptions.RunContinuationsAsynchronously);
		provider.AuthenticationStateChanged += async state =>
		{
			if ((await state.ConfigureAwait(false)).User.Identity?.IsAuthenticated != true)
			{
				signedOut.TrySetResult();
			}
		};
		ClaimsPrincipal admin = new(new ClaimsIdentity(
			[new Claim(ClaimTypes.NameIdentifier, "auth0|ada"), new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole)],
			"Cookies"));

		// Act
		provider.SetAuthenticationState(Task.FromResult(new AuthenticationState(admin)));
		Task revalidated = stillMember ? secondCheck.Task : signedOut.Task;
		await revalidated.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

		// Assert
		removals.Contains("auth0|ada").Should().Be(!stillMember);
	}
}
