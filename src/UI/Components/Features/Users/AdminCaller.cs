// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminCaller.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

namespace UI.Components.Features.Users;

/// <summary>
///   Confirms the caller of a Role change is an Admin, both in their claims and in the Tenant now, and records in
///   <see cref="AdminRemovals" /> a loss of Admin access the Tenant check finds, or a lookup the Tenant forbids, as
///   <c>AdminRevalidationHandler</c> does. A forbidden lookup is also logged as an Error, carrying only its code, since
///   it means the Machine to Machine application has lost a scope.
/// </summary>
internal static partial class AdminCaller
{
	/// <summary>
	///   Checks <paramref name="admin" /> is an authenticated Admin with a User identifier, then that the Tenant still
	///   assigns them the Admin Role: the circuit's claims can be stale for up to <c>AdminRevalidation:Interval</c>.
	///   When the Tenant no longer assigns them the Admin Role, or no longer has them at all (the lookup fails with
	///   <c>User.NotFound</c>), or the lookup of their Roles fails with <c>ManagementApi.Forbidden</c>, the removal is
	///   remembered in <paramref name="adminRemovals" />, so their cookie session ends on its next request, matching
	///   <c>AdminRevalidationHandler</c>; that forbidden lookup is also logged as an Error. A caller turned away by their
	///   claims makes no Management API call and records nothing.
	/// </summary>
	/// <param name="managementApi">The Management API boundary.</param>
	/// <param name="adminRemovals">
	///   Where a removal of the caller's Admin access, found by the Tenant check or by a lookup of their Roles that fails
	///   with <c>ManagementApi.Forbidden</c>, is recorded.
	/// </param>
	/// <param name="logger">
	///   Where a lookup of the caller's Roles that fails with <c>ManagementApi.Forbidden</c> is logged as an Error, with
	///   its code and no User data.
	/// </param>
	/// <param name="admin">The signed-in caller, from the circuit's authentication state.</param>
	/// <param name="cancellationToken">Cancels the Management API call.</param>
	/// <returns>
	///   Success; <see cref="RoleChangeErrors.AdminRequired" /> for a caller who isn't an Admin by their claims or in the
	///   Tenant, or whom the Tenant no longer has; or any other failure of the lookup of their Roles (rate limited,
	///   forbidden, unavailable), passed through with its code and message. Of these, only a forbidden lookup is
	///   recorded in <paramref name="adminRemovals" />; the others record nothing.
	/// </returns>
	public static async Task<Result> ConfirmAsync(IManagementApi managementApi, AdminRemovals adminRemovals,
		ILogger logger, ClaimsPrincipal admin, CancellationToken cancellationToken)
	{
		string? adminId = admin.FindFirst(ClaimTypes.NameIdentifier)?.Value;
		if (admin.Identity?.IsAuthenticated != true || !admin.IsInRole(ApplicationConstants.AdminRole) ||
			string.IsNullOrWhiteSpace(adminId))
		{
			return Result.Fail(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage);
		}

		Result<IReadOnlyList<RoleSummary>> roles =
			await managementApi.ListUserRolesAsync(adminId, cancellationToken).ConfigureAwait(false);
		if (roles.Failure)
		{
			// A failed Result always has an Error.
			ResultError error = roles.Error!;

			// A caller the Tenant no longer has isn't an Admin, as AdminRevalidationHandler also decides.
			if (error.Code == ManagementApiErrors.UserNotFound)
			{
				return RejectRemovedAdmin(adminRemovals, adminId);
			}

			// A forbidden lookup counts as a removal, as AdminRevalidationHandler also decides, so the caller's cookie
			// session ends on its next request; its failure is still passed through with its code and message.
			if (error.Code == ManagementApiErrors.Forbidden)
			{
				adminRemovals.Remember(adminId);

				// A lost scope would otherwise go unnoticed.
				LogCallerLookupForbidden(logger, error.Code);
			}

			return Result.Fail(error.Code, error.Message);
		}

		bool isAdmin = (roles.Value ?? []).Any(role =>
			string.Equals(role.Name, ApplicationConstants.AdminRole, StringComparison.Ordinal));

		return isAdmin ? Result.Ok() : RejectRemovedAdmin(adminRemovals, adminId);
	}

	// Only the code is logged: never the caller's identifier, a token or other User data.
	[LoggerMessage(Level = LogLevel.Error,
		Message = "Confirming a Role change's Admin caller failed with {ErrorCode}; their access is removed because the " +
			"Machine to Machine application isn't allowed the call")]
	private static partial void LogCallerLookupForbidden(ILogger logger, string errorCode);

	private static Result RejectRemovedAdmin(AdminRemovals adminRemovals, string adminId)
	{
		// Remembered, so the caller's cookie session ends on its next request rather than when its check falls due.
		adminRemovals.Remember(adminId);

		return Result.Fail(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage);
	}
}
