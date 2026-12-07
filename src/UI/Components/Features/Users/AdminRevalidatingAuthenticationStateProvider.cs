// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminRevalidatingAuthenticationStateProvider.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.Extensions.Options;

namespace UI.Components.Features.Users;

/// <summary>
///   The circuit's authentication state provider. On an interval it asks <see cref="AdminRevalidationHandler" />
///   whether the signed-in User's state is still valid, and when it isn't, Blazor switches the circuit's
///   authentication state to unauthenticated. That only changes the state: each open interactive page has to react to
///   it, as <see cref="UsersList" /> does by dropping the Users it loaded. A reload still re-admits the User until their
///   next sign-in, because the cookie carries the Admin claim.
/// </summary>
/// <param name="loggerFactory">The base class's logger factory.</param>
/// <param name="scopeFactory">Creates a scope per check: the provider outlives the request scope the handler needs.</param>
/// <param name="options">The interval between checks.</param>
public sealed class AdminRevalidatingAuthenticationStateProvider(
	ILoggerFactory loggerFactory,
	IServiceScopeFactory scopeFactory,
	IOptions<AdminRevalidationOptions> options) : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
	/// <inheritdoc />
	protected override TimeSpan RevalidationInterval => options.Value.Interval;

	/// <inheritdoc />
	protected override async Task<bool> ValidateAuthenticationStateAsync(AuthenticationState authenticationState,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(authenticationState);

		AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
		await using (scope.ConfigureAwait(false))
		{
			AdminRevalidationHandler handler = scope.ServiceProvider.GetRequiredService<AdminRevalidationHandler>();

			return await handler.IsStillValidAsync(authenticationState.User, cancellationToken).ConfigureAwait(false);
		}
	}
}
