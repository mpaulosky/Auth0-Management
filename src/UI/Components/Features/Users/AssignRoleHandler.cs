// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AssignRoleHandler.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

using System.Security.Claims;

using Domain.Abstractions;

using FluentValidation;
using FluentValidation.Results;

namespace UI.Components.Features.Users;

/// <summary>
///   Assigns a Role to a User for a signed-in Admin.
/// </summary>
/// <param name="managementApi">The Management API boundary.</param>
/// <param name="validator">Validates the <see cref="AssignRoleCommand" />.</param>
/// <param name="adminAccess">
///   Confirms the caller is an Admin by their claims and in the Tenant now, and remembers a removal of their Admin
///   access it finds, so their cookie session ends.
/// </param>
/// <param name="usersCache">
///   The Users page's cache, cleared once the Management API call is made, so the list shows what the Tenant now holds.
/// </param>
public sealed class AssignRoleHandler(IManagementApi managementApi, IValidator<AssignRoleCommand> validator,
	AdminAccess adminAccess, UsersAndRolesCache? usersCache = null)
{
	/// <summary>
	///   Validates <paramref name="command" />, checks <paramref name="admin" /> is a signed-in Admin whom the Tenant
	///   still assigns the Admin Role, and assigns the Role through the Management API.
	/// </summary>
	/// <param name="command">The User and the Role.</param>
	/// <param name="admin">The signed-in caller, from the circuit's authentication state.</param>
	/// <param name="cancellationToken">Cancels the Management API call.</param>
	/// <returns>
	///   Success; or a failure with <c>User.IdRequired</c> or <c>Role.IdRequired</c> for an invalid command,
	///   <see cref="RoleChangeErrors.AdminRequired" /> for a caller who isn't an Admin with a User identifier, by their
	///   claims, or whom the Tenant no longer assigns the Admin Role or no longer has (<see cref="AdminAccess" />
	///   records these two Tenant cases in <see cref="AdminRemovals" />), <c>ManagementApi.Forbidden</c> with its code
	///   and message when the lookup of the caller's Roles is forbidden (also recorded there), or the failed
	///   Management API call's failure, with its code and message.
	/// </returns>
	public async Task<Result> HandleAsync(AssignRoleCommand command, ClaimsPrincipal admin,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(command);
		ArgumentNullException.ThrowIfNull(admin);

		ValidationResult validation = await validator.ValidateAsync(command, cancellationToken).ConfigureAwait(false);
		if (!validation.IsValid)
		{
			ValidationFailure error = validation.Errors[0];

			return Result.Fail(error.ErrorCode, error.ErrorMessage);
		}

		// The page already requires the Admin policy, but its claim can be stale, so the Tenant has the last word.
		Result caller = await adminAccess.ConfirmRoleChangeCallerAsync(admin, cancellationToken).ConfigureAwait(false);
		if (caller.Failure)
		{
			return caller;
		}

		try
		{
			return await managementApi.AssignRoleAsync(command.UserId, command.RoleId, cancellationToken)
				.ConfigureAwait(false);
		}
		finally
		{
			// Even a failed or interrupted call may have changed the Tenant, so the list is read again either way.
			usersCache?.Clear();
		}
	}
}
