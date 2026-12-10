// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     InMemorySignInHandler.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.InMemory
// =============================================

using System.Security.Claims;
using System.Text.Encodings.Web;

using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace UI.InMemory;

/// <summary>
///   A made-up sign-in that stands in for Auth0's: it builds the principal the Auth0 sign-in would, for whoever
///   <see cref="FindUser" /> finds on the request. It never adds <see cref="ClaimTypes.Role" /> itself: mapping the role
///   claim is the app's own job.
/// </summary>
/// <param name="options">The scheme's options.</param>
/// <param name="logger">The logger factory.</param>
/// <param name="encoder">The URL encoder.</param>
public abstract class InMemorySignInHandler(
	IOptionsMonitor<AuthenticationSchemeOptions> options,
	ILoggerFactory logger,
	UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
	/// <summary>
	///   Finds who is signed in from the request.
	/// </summary>
	/// <returns>The signed-in user, or <see langword="null" /> for a Visitor.</returns>
	protected abstract InMemoryUser? FindUser();

	/// <inheritdoc />
	protected sealed override Task<AuthenticateResult> HandleAuthenticateAsync()
	{
		if (FindUser() is not { } user)
		{
			return Task.FromResult(AuthenticateResult.NoResult());
		}

		// Auth0's ID token carries the OIDC "name" claim under that literal type, and its sign-in reads the name from it.
		List<Claim> claims =
		[
			new Claim(ClaimTypes.NameIdentifier, user.Id),
			new Claim("name", user.Name),
		];
		claims.AddRange(user.RoleClaims.Where(value => !string.IsNullOrEmpty(value))
			.Select(value => new Claim(user.RoleClaimType, value)));

		ClaimsIdentity identity = new(claims, Scheme.Name, "name", ClaimTypes.Role);

		return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
	}
}
