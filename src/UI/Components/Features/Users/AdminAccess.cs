// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminAccess.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using System.Collections.Concurrent;
using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.Extensions.Options;

namespace UI.Components.Features.Users;

/// <summary>
///   Decides whether a signed-in Admin keeps their Admin access, for the caller of a Role change, an open circuit and a
///   request's cookie session alike. Their access ends when the Tenant no longer has them (<c>User.NotFound</c>), when
///   the lookup of their Roles is <c>ManagementApi.Forbidden</c>, or when their Roles in the Tenant no longer include
///   the Admin Role; any other failed lookup is transient. It remembers each removal it finds, so a cookie session that
///   signed in at or before it ends on its next request without another Management API call.
/// </summary>
/// <remarks>
///   <para>
///     A deliberate app-wide singleton: an open circuit's revalidation, the request-time check and a Role change's
///     caller check find removals, and every Admin request reads them, so it's thread-safe. A removal is kept until the
///     app restarts, even after the User signs in again, so an older copy of their cookie stays refused while a session
///     that signed in after the removal is checked as usual. It lives only in memory; after an app restart the
///     request-time check's Interval catches a removal.
///   </para>
///   <para>
///     Each check reads the Admin's own Roles in one Management API call (more only when they hold 100 or more Roles),
///     rather than listing the Tenant's Roles to find the Admin Role and then its Users, so every check spends as few
///     calls as it can. The call needs the <c>read:users</c>, <c>read:roles</c> and <c>read:role_members</c> scopes,
///     which the app already has. It caches no Roles, so a renamed or recreated Admin Role is seen at the next check.
///   </para>
///   <para>
///     A <c>ManagementApi.Forbidden</c> answer means the Machine to Machine application lost one of those scopes, so it
///     is logged as an Error, carrying only its code, and losing a scope doesn't quietly turn the check off. A removal
///     found through <c>User.NotFound</c> or a missing Admin Role is logged nowhere, since it isn't a failure.
///     Revalidation logs a transient failure, including a token request that fails and comes back as
///     <c>ManagementApi.Unavailable</c>, as a Warning; a Role change's caller check passes it back instead.
///   </para>
/// </remarks>
/// <param name="managementApi">The Management API boundary the Admin's Roles are read through.</param>
/// <param name="timeProvider">The clock the time of a removal, and the age of a cookie session's check, come from.</param>
/// <param name="options">The Interval between two checks of one cookie session.</param>
/// <param name="logger">Logs a forbidden lookup as an Error, and revalidation's transient failures as Warnings.</param>
public sealed partial class AdminAccess(
	IManagementApi managementApi,
	TimeProvider timeProvider,
	IOptions<AdminRevalidationOptions> options,
	ILogger<AdminAccess> logger)
{
	// When each User's Admin access was last found removed.
	private readonly ConcurrentDictionary<string, DateTimeOffset> _removedAt = new(StringComparer.Ordinal);

	// What the Tenant's answer means for the Admin's access.
	private enum Verdict
	{
		StillAdmin,
		Removed,
		RemovedForbidden,
		Transient,
	}

	/// <summary>
	///   Confirms the caller of a Role change, or of a change to a User's Profile Fields, is an Admin, both by their
	///   claims and in the Tenant now: the circuit's claims can be stale for up to <c>AdminRevalidation:Interval</c>. A
	///   caller turned away by their claims makes no Management API call and records nothing.
	/// </summary>
	/// <param name="caller">The signed-in caller, from the circuit's authentication state.</param>
	/// <param name="cancellationToken">Cancels the Management API call; a cancellation propagates.</param>
	/// <returns>
	///   Success; <see cref="RoleChangeErrors.AdminRequired" /> for a caller who isn't an authenticated Admin with a
	///   non-blank identifier by their claims, whose Roles in the Tenant no longer include the Admin Role, or whom the
	///   Tenant no longer has; or any other failure of the lookup of their Roles, passed back with its code and message.
	///   Of these, only the two Tenant removals and a <c>ManagementApi.Forbidden</c> lookup are remembered as removals, and
	///   only the forbidden lookup is logged.
	/// </returns>
	public async Task<Result> ConfirmRoleChangeCallerAsync(ClaimsPrincipal caller, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(caller);

		string? callerId = caller.FindFirst(ClaimTypes.NameIdentifier)?.Value;
		if (!IsAdminByClaims(caller) || string.IsNullOrWhiteSpace(callerId))
		{
			return Result.Fail(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage);
		}

		(Verdict verdict, ResultError? error) = await CheckTenantAsync(callerId, cancellationToken).ConfigureAwait(false);
		switch (verdict)
		{
			case Verdict.StillAdmin:
				return Result.Ok();
			case Verdict.RemovedForbidden:
				// A lost scope would otherwise go unnoticed; the failure is still passed back with its code and message.
				LogRoleChangeCallerForbidden(error!.Code);

				return Result.Fail(error.Code, error.Message);
			case Verdict.Removed:
				return Result.Fail(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage);
			default:
				// A transient lookup failure, which the Role change shows rather than logs. CheckTenantAsync gives every
				// failed verdict its error.
				return Result.Fail(error!.Code, error.Message);
		}
	}

	/// <summary>
	///   Decides what happens to a signed-in User's session: an open circuit's, or a request's cookie session's. Only an
	///   Admin by their claims is checked: their access ends at once when <paramref name="cookie" /> signed in at or
	///   before a removal remembered for them, and otherwise the Tenant is asked, at most once per
	///   <see cref="AdminRevalidationOptions.Interval" /> for a cookie session and every time for a circuit. Each removal
	///   the Tenant's answer shows for a non-blank identifier is remembered.
	/// </summary>
	/// <param name="user">
	///   The circuit's User, or a request's cookie principal once its Auth0 role claim is mapped onto Roles.
	/// </param>
	/// <param name="cookie">
	///   A cookie session's sign-in and last-check times, or <see langword="null" /> for a circuit, which skips the
	///   remembered removals and the Interval: it always asks the Tenant.
	/// </param>
	/// <param name="cancellationToken">Cancels the Management API call; a cancellation propagates.</param>
	/// <returns>
	///   <see cref="AdminSessionVerdict.NotAdmin" /> for a Visitor or a User without the Admin Role.
	///   <see cref="AdminSessionVerdict.Ended" /> for a cookie session that signed in at or before a remembered removal,
	///   an Admin with no identifier or a blank one whose check is due, one whose Roles in the Tenant no longer include
	///   the Admin Role, a User the Tenant no longer has, or a lookup that failed with
	///   <see cref="ManagementApiErrors.Forbidden" />, which also logs an Error.
	///   <see cref="AdminSessionVerdict.StillAdminNotChecked" /> for a cookie session checked less than an Interval ago.
	///   <see cref="AdminSessionVerdict.StillAdminChecked" /> for an Admin whose Roles in the Tenant include the Admin
	///   Role, or when the lookup failed with any other code, which keeps their access until the next check and logs a
	///   Warning.
	/// </returns>
	public async Task<AdminSessionVerdict> CheckSessionAsync(ClaimsPrincipal user, CookieSessionTimes? cookie,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(user);

		if (!IsAdminByClaims(user))
		{
			return AdminSessionVerdict.NotAdmin;
		}

		string? userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
		if (cookie is not null)
		{
			// The sign-in time, not the ticket's IssuedUtc: a renewal stamps a new IssuedUtc, so a session renewed after a
			// removal would look newer than it.
			if (!string.IsNullOrWhiteSpace(userId) && IsRemovedSince(userId, cookie.SignedInAt))
			{
				return AdminSessionVerdict.Ended;
			}

			if (cookie.LastCheck is { } last && timeProvider.GetUtcNow() - last < options.Value.Interval)
			{
				return AdminSessionVerdict.StillAdminNotChecked;
			}
		}

		if (string.IsNullOrWhiteSpace(userId))
		{
			return AdminSessionVerdict.Ended;
		}

		(Verdict verdict, ResultError? error) = await CheckTenantAsync(userId, cancellationToken).ConfigureAwait(false);
		switch (verdict)
		{
			case Verdict.StillAdmin:
				return AdminSessionVerdict.StillAdminChecked;
			case Verdict.RemovedForbidden:
				// CheckTenantAsync gives every failed verdict its error.
				LogRevalidationForbidden(error!.Code);
				return AdminSessionVerdict.Ended;
			case Verdict.Removed:
				return AdminSessionVerdict.Ended;
			default:
				// CheckTenantAsync gives every failed verdict its error.
				LogRevalidationFailed(error!.Code);
				return AdminSessionVerdict.StillAdminChecked;
		}
	}

	private static bool IsAdminByClaims(ClaimsPrincipal principal)
	{
		return principal.Identity?.IsAuthenticated == true && principal.IsInRole(ApplicationConstants.AdminRole);
	}

	// The one Tenant lookup and its classification, which remembers each removal it finds so the Admin's cookie session
	// ends on its next request rather than when its own check falls due. It keeps the later of this and any earlier
	// removal, so a clock that steps back doesn't shorten what's refused.
	private async Task<(Verdict Verdict, ResultError? Error)> CheckTenantAsync(string userId,
		CancellationToken cancellationToken)
	{
		Result<IReadOnlyList<RoleSummary>> roles =
			await managementApi.ListUserRolesAsync(userId, cancellationToken).ConfigureAwait(false);

		Verdict verdict;
		if (roles.Failure)
		{
			// A failed Result always has an Error.
			string code = roles.Error!.Code;
			verdict = code switch
			{
				// The Tenant no longer has the User: a removal, not a failure.
				ManagementApiErrors.UserNotFound => Verdict.Removed,
				ManagementApiErrors.Forbidden => Verdict.RemovedForbidden,
				_ => Verdict.Transient,
			};
		}
		else
		{
			bool isAdmin = (roles.Value ?? []).Any(role =>
				string.Equals(role.Name, ApplicationConstants.AdminRole, StringComparison.Ordinal));
			verdict = isAdmin ? Verdict.StillAdmin : Verdict.Removed;
		}

		if (verdict is Verdict.Removed or Verdict.RemovedForbidden)
		{
			DateTimeOffset now = timeProvider.GetUtcNow();
			_removedAt.AddOrUpdate(userId, now, (_, removedAt) => removedAt > now ? removedAt : now);
		}

		return (verdict, roles.Error);
	}

	// A session whose sign-in time isn't known counts as signed in before any removal.
	private bool IsRemovedSince(string userId, DateTimeOffset? signedInAt)
	{
		return _removedAt.TryGetValue(userId, out DateTimeOffset removedAt) &&
			(signedInAt is not { } signedIn || signedIn <= removedAt);
	}

	// Only the code is logged: never the caller's identifier, a token or other User data.
	[LoggerMessage(Level = LogLevel.Error,
		Message = "Confirming a Role change's Admin caller failed with {ErrorCode}; their access is removed because the " +
			"Machine to Machine application isn't allowed the call")]
	private partial void LogRoleChangeCallerForbidden(string errorCode);

	[LoggerMessage(Level = LogLevel.Error,
		Message = "Revalidating an Admin's access failed with {ErrorCode}; their access is removed because the Machine " +
			"to Machine application isn't allowed the call")]
	private partial void LogRevalidationForbidden(string errorCode);

	[LoggerMessage(Level = LogLevel.Warning,
		Message = "Revalidating an Admin's access failed with {ErrorCode}; their access stays until the next check")]
	private partial void LogRevalidationFailed(string errorCode);
}
