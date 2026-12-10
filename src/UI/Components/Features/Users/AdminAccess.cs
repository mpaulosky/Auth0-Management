// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminAccess.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

namespace UI.Components.Features.Users;

/// <summary>
///   Decides whether a signed-in Admin keeps their Admin access, for the caller of a Role change, an open circuit and a
///   request's cookie session alike. Their access ends when the Tenant no longer has them (<c>User.NotFound</c>), when
///   the lookup of their Roles is <c>ManagementApi.Forbidden</c>, or when their Roles in the Tenant no longer include
///   the Admin Role; any other failed lookup is transient. Each removal it finds is remembered in
///   <see cref="AdminRemovals" />, so the Admin's cookie session ends on its next request, and nothing else records one.
/// </summary>
/// <remarks>
///   <para>
///     Each check reads the Admin's own Roles in one Management API call (more only when they hold 100 or more Roles),
///     rather than listing the Tenant's Roles to find the Admin Role and then its Users, so every check spends as few
///     calls as it can. The call needs the <c>read:users</c>, <c>read:roles</c> and <c>read:role_members</c> scopes,
///     which the app already has. It caches nothing, so a renamed or recreated Admin Role is seen at the next check.
///   </para>
///   <para>
///     A <c>ManagementApi.Forbidden</c> answer means the Machine to Machine application lost one of those scopes, so it
///     is logged as an Error, carrying only its code, and losing a scope doesn't quietly turn the check off. A removal
///     found through <c>User.NotFound</c> or a missing Admin Role is logged nowhere, since it isn't a failure.
///     Revalidation logs a transient failure, including a token request that fails and comes back as
///     <c>ManagementApi.Unavailable</c>, as a Warning; a Role change's caller check passes it back instead.
///   </para>
/// </remarks>
public sealed partial class AdminAccess
{
	private readonly IManagementApi _managementApi;
	private readonly AdminRemovals _adminRemovals;
	private readonly ILogger<AdminAccess> _logger;

	/// <summary>
	///   Creates the module.
	/// </summary>
	/// <param name="managementApi">The Management API boundary the Admin's Roles are read through.</param>
	/// <param name="adminRemovals">Where each removal of an Admin's access it finds is remembered.</param>
	/// <param name="logger">Logs a forbidden lookup as an Error, and revalidation's transient failures as Warnings.</param>
	public AdminAccess(IManagementApi managementApi, AdminRemovals adminRemovals, ILogger<AdminAccess> logger)
	{
		_managementApi = managementApi;
		_adminRemovals = adminRemovals;
		_logger = logger;
	}

	// What the Tenant's answer means for the Admin's access.
	private enum Verdict
	{
		StillAdmin,
		Removed,
		RemovedForbidden,
		Transient,
	}

	/// <summary>
	///   Confirms the caller of a Role change is an Admin, both by their claims and in the Tenant now: the circuit's
	///   claims can be stale for up to <c>AdminRevalidation:Interval</c>. A caller turned away by their claims makes no
	///   Management API call and records nothing.
	/// </summary>
	/// <param name="caller">The signed-in caller, from the circuit's authentication state.</param>
	/// <param name="cancellationToken">Cancels the Management API call; a cancellation propagates.</param>
	/// <returns>
	///   Success; <see cref="RoleChangeErrors.AdminRequired" /> for a caller who isn't an authenticated Admin with a
	///   non-blank identifier by their claims, whose Roles in the Tenant no longer include the Admin Role, or whom the
	///   Tenant no longer has; or any other failure of the lookup of their Roles, passed back with its code and message.
	///   Of these, only the two Tenant removals and a <c>ManagementApi.Forbidden</c> lookup are remembered in
	///   <see cref="AdminRemovals" />, and only the forbidden lookup is logged.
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
	///   Checks whether a signed-in User may keep the authentication state they have, for an open circuit's User and
	///   for a request's cookie session alike: an Admin keeps it only while their Roles in the Tenant include the Admin
	///   Role. Each removal it finds for a non-blank identifier is remembered in <see cref="AdminRemovals" />.
	/// </summary>
	/// <param name="user">
	///   The circuit's User, or a request's cookie principal once its Auth0 role claim is mapped onto Roles.
	/// </param>
	/// <param name="cancellationToken">Cancels the Management API call; a cancellation propagates.</param>
	/// <returns>
	///   <see langword="true" /> for a Visitor, a User without the Admin Role, an Admin whose Roles in the Tenant
	///   include the Admin Role, or when the lookup failed with any code but <see cref="ManagementApiErrors.Forbidden" />
	///   or <see cref="ManagementApiErrors.UserNotFound" />, which keeps the state until the next check and logs a
	///   Warning. <see langword="false" /> for an Admin with no identifier or a blank one, one whose Roles in the Tenant
	///   no longer include the Admin Role, a User the Tenant no longer has, or when the lookup failed with
	///   <see cref="ManagementApiErrors.Forbidden" />, which also logs an Error.
	/// </returns>
	public async Task<bool> IsStillValidAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(user);

		if (!IsAdminByClaims(user))
		{
			return true;
		}

		string? userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
		if (string.IsNullOrWhiteSpace(userId))
		{
			return false;
		}

		(Verdict verdict, ResultError? error) = await CheckTenantAsync(userId, cancellationToken).ConfigureAwait(false);
		switch (verdict)
		{
			case Verdict.StillAdmin:
				return true;
			case Verdict.RemovedForbidden:
				// CheckTenantAsync gives every failed verdict its error.
				LogRevalidationForbidden(error!.Code);

				return false;
			case Verdict.Removed:
				return false;
			default:
				// CheckTenantAsync gives every failed verdict its error.
				LogRevalidationFailed(error!.Code);

				return true;
		}
	}

	private static bool IsAdminByClaims(ClaimsPrincipal principal)
	{
		return principal.Identity?.IsAuthenticated == true && principal.IsInRole(ApplicationConstants.AdminRole);
	}

	// The one Tenant lookup and its classification, which remembers each removal it finds so the Admin's cookie session
	// ends on its next request rather than when its own check falls due.
	private async Task<(Verdict Verdict, ResultError? Error)> CheckTenantAsync(string userId,
		CancellationToken cancellationToken)
	{
		Result<IReadOnlyList<RoleSummary>> roles =
			await _managementApi.ListUserRolesAsync(userId, cancellationToken).ConfigureAwait(false);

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
			_adminRemovals.Remember(userId);
		}

		return (verdict, roles.Error);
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
