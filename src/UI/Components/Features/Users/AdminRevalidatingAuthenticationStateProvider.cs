// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminRevalidatingAuthenticationStateProvider.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.Extensions.Options;

namespace UI.Components.Features.Users;

/// <summary>
///   The circuit's authentication state provider. On an interval it asks <see cref="AdminAccess" /> whether the
///   signed-in User's state is still valid, and when it isn't, Blazor switches the circuit's authentication state to
///   unauthenticated. That only changes the state: each open interactive page has to react to it, as
///   <see cref="UsersList" /> does by dropping the Users it loaded. A circuit has no cookie times, so every check asks
///   the Tenant. <see cref="AdminAccess" /> also remembers a removal it finds, so the User's next request ends the
///   cookie session at once, through <see cref="AdminSessionValidator" />, without another Management API call.
/// </summary>
/// <param name="loggerFactory">The base class's logger factory.</param>
/// <param name="adminAccess">Decides whether the circuit's User keeps their Admin access.</param>
/// <param name="options">The interval between checks.</param>
public sealed class AdminRevalidatingAuthenticationStateProvider(
	ILoggerFactory loggerFactory,
	AdminAccess adminAccess,
	IOptions<AdminRevalidationOptions> options) : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
	/// <inheritdoc />
	protected override TimeSpan RevalidationInterval => options.Value.Interval;

	/// <inheritdoc />
	protected override async Task<bool> ValidateAuthenticationStateAsync(AuthenticationState authenticationState,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(authenticationState);

		AdminSessionVerdict verdict = await adminAccess
			.CheckSessionAsync(authenticationState.User, cookie: null, cancellationToken)
			.ConfigureAwait(false);

		return verdict != AdminSessionVerdict.Ended;
	}
}
