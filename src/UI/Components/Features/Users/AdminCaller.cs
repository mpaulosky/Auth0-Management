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
///   Confirms the caller of a Role change is an Admin, both in their claims and in the Tenant now.
/// </summary>
internal static class AdminCaller
{
	/// <summary>
	///   Checks <paramref name="admin" /> is an authenticated Admin with a User identifier, then that the Tenant still
	///   assigns them the Admin Role: the circuit's claims can be stale for up to <c>AdminRevalidation:Interval</c>.
	/// </summary>
	/// <param name="managementApi">The Management API boundary.</param>
	/// <param name="admin">The signed-in caller, from the circuit's authentication state.</param>
	/// <param name="cancellationToken">Cancels the Management API call.</param>
	/// <returns>
	///   Success; <see cref="RoleChangeErrors.AdminRequired" /> for a caller who isn't an Admin by their claims or in the
	///   Tenant; or the failure of the lookup of their Roles, with its code and message.
	/// </returns>
	public static async Task<Result> ConfirmAsync(IManagementApi managementApi, ClaimsPrincipal admin,
		CancellationToken cancellationToken)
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

			return Result.Fail(error.Code, error.Message);
		}

		bool isAdmin = (roles.Value ?? []).Any(role =>
			string.Equals(role.Name, ApplicationConstants.AdminRole, StringComparison.Ordinal));

		return isAdmin
			? Result.Ok()
			: Result.Fail(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage);
	}
}
