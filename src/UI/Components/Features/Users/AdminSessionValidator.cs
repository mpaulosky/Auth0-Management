// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminSessionValidator.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

using Domain.Constants;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;

namespace UI.Components.Features.Users;

/// <summary>
///   Checks, on each request from a cookie session that carries the Admin Role, that the User still holds the Admin
///   Role in the Tenant, and ends the cookie session when they don't. It asks <see cref="AdminAccess" />
///   at most once per <see cref="AdminRevalidationOptions.Interval" /> for a session, though requests already in
///   flight when a check falls due may each ask, and refuses at once a session that signed in at or before the User's
///   latest removal <see cref="AdminRemovals" /> remembers. A session's sign-in time is when Auth0 issued its ID token,
///   not when the sign-in completed here, so a sign-in Auth0 issued before a removal is refused however late it
///   completes. That compares Auth0's clock, in whole seconds, with the server's, so it's only as exact as the two
///   clocks agree; the interval check covers the rest. A removal its own check finds is remembered there too, by
///   <see cref="AdminAccess" />, so an older copy of the cookie is refused at once, even after the User signs in again.
///   <see cref="AdminSessionEvents" /> runs it from the authentication schemes' events, except on the sign-out request
///   (see <see cref="AdminSessionEvents.WrapCookieEvents(CookieAuthenticationEvents)" />).
///   It never adds Roles: a newly granted Role still needs a fresh sign-in.
/// </summary>
/// <param name="adminAccess">
///   Decides whether the session's User still holds the Admin Role, and remembers a removal it finds.
/// </param>
/// <param name="removals">The removals open circuits, Role changes and earlier requests have found.</param>
/// <param name="claimsTransformation">
///   Maps the cookie principal's Auth0 role claim onto <see cref="ClaimTypes.Role" />, which the cookie principal
///   hasn't been through yet.
/// </param>
/// <param name="timeProvider">The clock the time of a check comes from, and that caps the time of a sign-in.</param>
/// <param name="options">The interval between two checks of one cookie session.</param>
public sealed class AdminSessionValidator(
	AdminAccess adminAccess,
	AdminRemovals removals,
	IClaimsTransformation claimsTransformation,
	TimeProvider timeProvider,
	IOptions<AdminRevalidationOptions> options)
{
	/// <summary>
	///   The authentication ticket's property item that holds the time of the session's last check, in the round-trip
	///   (<c>O</c>) format.
	/// </summary>
	public const string LastCheckItemKey = ".AdminRevalidation.LastCheck";

	/// <summary>
	///   The authentication ticket's property item that holds the time the session signed in, in the round-trip
	///   (<c>O</c>) format: when Auth0 issued the sign-in's ID token, never later than the server's clock at sign-in.
	///   Only sign-in writes it, and a renewal copies it unchanged, so a renewed session keeps the time it first signed
	///   in. A sign-in whose ID token carried no readable issue time has none, so it counts as signed in before any
	///   removal.
	/// </summary>
	public const string SignedInItemKey = ".AdminRevalidation.SignedIn";

	/// <summary>
	///   The authentication property item that carries the time Auth0 issued the sign-in's ID token (its <c>iat</c>),
	///   in the round-trip (<c>O</c>) format, from the OpenID Connect scheme's <c>OnTokenValidated</c> event to the
	///   cookie scheme's <c>OnSigningIn</c> event, which removes it. It holds only the time, never the token.
	/// </summary>
	public const string IdTokenIssuedItemKey = ".AdminRevalidation.IdTokenIssued";

	// The iat values DateTimeOffset can hold; one outside them can't be read as a time.
	private static readonly long UnixMinSeconds = DateTimeOffset.MinValue.ToUnixTimeSeconds();
	private static readonly long UnixMaxSeconds = DateTimeOffset.MaxValue.ToUnixTimeSeconds();

	/// <summary>
	///   Runs from the cookie scheme's <c>OnValidatePrincipal</c> event: rejects the principal and signs the User out
	///   of the cookie scheme when they no longer hold the Admin Role, and records the time of each check it makes. A
	///   session that signed in at or before the User's latest remembered removal is refused the same way, without a
	///   Management API call.
	/// </summary>
	/// <param name="context">The cookie scheme's context for the request.</param>
	/// <returns>A task that completes when the check is done.</returns>
	public async Task ValidatePrincipalAsync(CookieValidatePrincipalContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		if (context.Principal is not { } cookiePrincipal)
		{
			return;
		}

		// The transformation gets a copy, so whatever it does, the cookie keeps the principal it was issued with.
		ClaimsPrincipal principal = await claimsTransformation
			.TransformAsync(new ClaimsPrincipal(cookiePrincipal.Identities.Select(identity => identity.Clone())))
			.ConfigureAwait(false);
		if (principal.Identity?.IsAuthenticated != true || !principal.IsInRole(ApplicationConstants.AdminRole))
		{
			return;
		}

		string? userId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
		// The sign-in time, not the ticket's IssuedUtc: a renewal stamps a new IssuedUtc, so a session renewed after a
		// removal would look newer than it.
		if (!string.IsNullOrWhiteSpace(userId) &&
			removals.IsRemovedSince(userId, ReadTime(context.Properties, SignedInItemKey)))
		{
			await EndSessionAsync(context).ConfigureAwait(false);

			return;
		}

		DateTimeOffset now = timeProvider.GetUtcNow();
		DateTimeOffset? lastCheck = ReadTime(context.Properties, LastCheckItemKey);
		if (lastCheck is { } last && now - last < options.Value.Interval)
		{
			return;
		}

		// A removal it finds is remembered, so an older copy of the cookie, replayed or sent alongside this request, is
		// refused at once rather than checked again, where a transient failure would keep access and renew the cookie.
		// It stays refused after the User signs in again, since it signed in before this removal.
		bool stillValid = await adminAccess.IsStillValidAsync(principal, context.HttpContext.RequestAborted)
			.ConfigureAwait(false);
		if (!stillValid)
		{
			await EndSessionAsync(context).ConfigureAwait(false);

			return;
		}

		WriteLastCheck(context.Properties, now);
		context.ShouldRenew = true;
	}

	/// <summary>
	///   Runs from the Auth0 OpenID Connect scheme's <c>OnTokenValidated</c> event: records when Auth0 issued the
	///   validated ID token, its <c>iat</c>, under <see cref="IdTokenIssuedItemKey" />, for <see cref="SigningInAsync" />
	///   to read. It records nothing when there's no token or the token has no readable <c>iat</c>.
	/// </summary>
	/// <param name="context">The OpenID Connect scheme's context for the validated ID token.</param>
	/// <returns>A completed task.</returns>
	public Task TokenValidatedAsync(TokenValidatedContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		// The token, not the principal: the OIDC handler's default claim actions strip iat from the principal. The
		// iat, not auth_time, which can be long before a fresh single-sign-on sign-in.
		// SecurityToken is declared non-nullable but stays unset until the handler validates a token.
		JwtSecurityToken? token = context.SecurityToken;
		string? issuedAt = token?.Claims.FirstOrDefault(claim => claim.Type == JwtRegisteredClaimNames.Iat)?.Value;
		if (context.Properties is { } properties &&
			long.TryParse(issuedAt, NumberStyles.Integer, CultureInfo.InvariantCulture, out long seconds) &&
			seconds >= UnixMinSeconds && seconds <= UnixMaxSeconds)
		{
			WriteTime(properties, IdTokenIssuedItemKey, DateTimeOffset.FromUnixTimeSeconds(seconds));
		}

		return Task.CompletedTask;
	}

	/// <summary>
	///   Runs from the cookie scheme's <c>OnSigningIn</c> event: Auth0 issued the User's Roles with the ID token, so the
	///   time it issued that token, never later than the clock's current time, is recorded as both the session's
	///   sign-in and its last check. A sign-in Auth0 issued at or before a removal remembered for the User is then
	///   refused at once, however late it completes, as far as Auth0's clock, in whole seconds, agrees with the
	///   server's; the interval check covers the rest. Without a readable issue time it records neither, so the session
	///   counts as signed in before any removal and its first request runs the check. Any removal remembered for the
	///   User is kept, so an older copy of their cookie stays refused.
	/// </summary>
	/// <param name="context">The cookie scheme's context for the sign-in.</param>
	/// <returns>A completed task.</returns>
	public Task SigningInAsync(CookieSigningInContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		DateTimeOffset? issuedAt = ReadTime(context.Properties, IdTokenIssuedItemKey);
		context.Properties.Items.Remove(IdTokenIssuedItemKey);
		if (issuedAt is not { } issued)
		{
			return Task.CompletedTask;
		}

		// Auth0's clock may run ahead of the server's; a sign-in can't have happened after now.
		DateTimeOffset now = timeProvider.GetUtcNow();
		DateTimeOffset signedIn = issued < now ? issued : now;
		WriteTime(context.Properties, SignedInItemKey, signedIn);
		WriteLastCheck(context.Properties, signedIn);

		return Task.CompletedTask;
	}

	// Only the app's cookie session ends; the User stays signed in to Auth0, so signing in again is quick and brings
	// the Roles they have then.
	private static async Task EndSessionAsync(CookieValidatePrincipalContext context)
	{
		context.RejectPrincipal();
		await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
	}

	// A ticket issued before the item existed has no recorded time: its check is due at once, and it counts as signed
	// in before any removal.
	private static DateTimeOffset? ReadTime(AuthenticationProperties properties, string key)
	{
		return properties.Items.TryGetValue(key, out string? value) &&
			DateTimeOffset.TryParseExact(value, "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind,
				out DateTimeOffset time)
				? time
				: null;
	}

	private static void WriteLastCheck(AuthenticationProperties properties, DateTimeOffset time)
	{
		WriteTime(properties, LastCheckItemKey, time);
	}

	private static void WriteTime(AuthenticationProperties properties, string key, DateTimeOffset time)
	{
		properties.Items[key] = time.ToString("O", CultureInfo.InvariantCulture);
	}
}
