// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminSessionValidator.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

using System.Globalization;
using System.Security.Claims;

using Domain.Constants;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;

namespace UI.Components.Features.Users;

/// <summary>
///   Checks, on each request from a cookie session that carries the Admin Role, that the User still holds the Admin
///   Role in the Tenant, and ends the cookie session when they don't. It asks <see cref="AdminRevalidationHandler" />
///   at most once per <see cref="AdminRevalidationOptions.Interval" /> for a session, though requests already in
///   flight when a check falls due may each ask, and refuses at once a session that signed in at or before the User's
///   latest removal <see cref="AdminRemovals" /> remembers. A removal its own check finds is remembered there too, so
///   an older copy of the cookie is refused at once, even after the User signs in again. The sign-out request skips
///   the check, so it can still end the User's sessions. It never adds Roles: a newly granted Role still needs a fresh
///   sign-in.
/// </summary>
/// <param name="handler">Decides whether the session's User still holds the Admin Role.</param>
/// <param name="removals">The removals open circuits and earlier requests have found.</param>
/// <param name="claimsTransformation">
///   Maps the cookie principal's Auth0 role claim onto <see cref="ClaimTypes.Role" />, which the cookie principal
///   hasn't been through yet.
/// </param>
/// <param name="timeProvider">The clock the time of a check and of a sign-in come from.</param>
/// <param name="options">The interval between two checks of one cookie session.</param>
public sealed class AdminSessionValidator(
	AdminRevalidationHandler handler,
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
	///   (<c>O</c>) format. Only sign-in writes it, and a renewal copies it unchanged, so a renewed session keeps the
	///   time it first signed in.
	/// </summary>
	public const string SignedInItemKey = ".AdminRevalidation.SignedIn";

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

		bool stillValid = await handler.IsStillValidAsync(principal, context.HttpContext.RequestAborted)
			.ConfigureAwait(false);
		if (!stillValid)
		{
			// Remembered so an older copy of the cookie, replayed or sent alongside this request, is refused at once
			// rather than checked again, where a transient failure would keep access and renew the cookie. It stays
			// refused after the User signs in again, since it signed in before this removal.
			if (!string.IsNullOrWhiteSpace(userId))
			{
				removals.Remember(userId);
			}

			await EndSessionAsync(context).ConfigureAwait(false);

			return;
		}

		WriteLastCheck(context.Properties, now);
		context.ShouldRenew = true;
	}

	/// <summary>
	///   Runs from the cookie scheme's <c>OnSigningIn</c> event: Auth0 has just issued the User's Roles, so the sign-in
	///   counts as the session's last check, and its time is recorded as the session's sign-in. Any removal remembered
	///   for the User is kept, so an older copy of their cookie stays refused.
	/// </summary>
	/// <param name="context">The cookie scheme's context for the sign-in.</param>
	/// <returns>A completed task.</returns>
	public Task SigningInAsync(CookieSigningInContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		DateTimeOffset now = timeProvider.GetUtcNow();
		WriteTime(context.Properties, SignedInItemKey, now);
		WriteLastCheck(context.Properties, now);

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
