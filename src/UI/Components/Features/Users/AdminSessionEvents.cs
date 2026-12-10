// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminSessionEvents.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

using UI.Security;

namespace UI.Components.Features.Users;

/// <summary>
///   Runs <see cref="AdminSessionValidator" />, which decides when an Admin's cookie session ends, from the
///   authentication schemes' events. Each wrapper first awaits the handler already set, so the Authentication
///   feature's and the Auth0 SDK's handlers keep running, and then resolves the request's scoped
///   <see cref="AdminSessionValidator" />. The cookie scheme's <c>OnValidatePrincipal</c> checks each request's
///   session, except the sign-out request's (see <see cref="WrapCookieEvents(CookieAuthenticationEvents)" />), and its
///   <c>OnSigningIn</c> records the session's sign-in time. The Auth0 OpenID Connect scheme's <c>OnTokenValidated</c>
///   records the ID token's issue time for the validator, unless the handler already set rejected the token;
///   <see cref="AdminSessionValidator" /> says what that time means.
/// </summary>
public static class AdminSessionEvents
{
	/// <summary>
	///   Wraps the cookie scheme's <c>OnValidatePrincipal</c> and <c>OnSigningIn</c> handlers already set in
	///   <paramref name="events" />, so each then runs <see cref="AdminSessionValidator" />. A request whose principal the
	///   handler already set rejected isn't checked, and neither is the sign-out request: signing out needs no Admin
	///   Role, and rejecting its principal would leave the sign-out endpoint an anonymous caller whose antiforgery token
	///   fails, so the Admin's sessions, Auth0's included, would never end.
	/// </summary>
	/// <param name="events">The cookie scheme's events, whose handlers are replaced by the wrapped ones.</param>
	public static void WrapCookieEvents(CookieAuthenticationEvents events)
	{
		ArgumentNullException.ThrowIfNull(events);

		Func<CookieValidatePrincipalContext, Task> validatePrincipal = events.OnValidatePrincipal;
		events.OnValidatePrincipal = async context =>
		{
			await validatePrincipal(context).ConfigureAwait(false);
			if (context.Principal is null)
			{
				return;
			}

			// Signing out needs no Admin Role, and rejecting the principal here would leave the sign-out endpoint an
			// anonymous caller whose antiforgery token fails, so the Auth0 session would never end. Routing runs before
			// authentication, so the request's endpoint is already known.
			if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<SignOutEndpointMetadata>() is not null)
			{
				return;
			}

			AdminSessionValidator validator =
				context.HttpContext.RequestServices.GetRequiredService<AdminSessionValidator>();
			await validator.ValidatePrincipalAsync(context).ConfigureAwait(false);
		};

		Func<CookieSigningInContext, Task> signingIn = events.OnSigningIn;
		events.OnSigningIn = async context =>
		{
			await signingIn(context).ConfigureAwait(false);
			AdminSessionValidator validator =
				context.HttpContext.RequestServices.GetRequiredService<AdminSessionValidator>();
			await validator.SigningInAsync(context).ConfigureAwait(false);
		};
	}

	/// <summary>
	///   Wraps the OpenID Connect scheme's <c>OnTokenValidated</c> handler already set in <paramref name="events" />, so
	///   it then records, through <see cref="AdminSessionValidator" />, when Auth0 issued the ID token. A token the
	///   handler already set rejected records no issue time.
	/// </summary>
	/// <param name="events">The OpenID Connect scheme's events, whose handler is replaced by the wrapped one.</param>
	public static void WrapOpenIdConnectEvents(OpenIdConnectEvents events)
	{
		ArgumentNullException.ThrowIfNull(events);

		Func<TokenValidatedContext, Task> tokenValidated = events.OnTokenValidated;
		events.OnTokenValidated = async context =>
		{
			await tokenValidated(context).ConfigureAwait(false);

			// The earlier handler failed the context: the token wasn't accepted, so there's no sign-in to time.
			if (context.Result?.Failure is not null)
			{
				return;
			}

			AdminSessionValidator validator =
				context.HttpContext.RequestServices.GetRequiredService<AdminSessionValidator>();
			await validator.TokenValidatedAsync(context).ConfigureAwait(false);
		};
	}
}
