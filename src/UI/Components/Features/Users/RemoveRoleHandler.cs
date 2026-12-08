// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     RemoveRoleHandler.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using FluentValidation;
using FluentValidation.Results;

namespace UI.Components.Features.Users;

/// <summary>
///   Removes a Role from a User for a signed-in Admin, but never the Admin's own Admin Role. Only that self-removal is
///   refused: one Admin can still remove another's Admin Role.
/// </summary>
/// <param name="managementApi">The Management API boundary.</param>
/// <param name="validator">Validates the <see cref="RemoveRoleCommand" />.</param>
/// <param name="adminRemovals">
///   Where the caller check records a caller whom the Tenant no longer has as an Admin, so their cookie session ends.
/// </param>
/// <param name="usersCache">
///   The Users page's cache, cleared once the Management API call is made, so the list shows what the Tenant now holds.
/// </param>
public sealed class RemoveRoleHandler(IManagementApi managementApi, IValidator<RemoveRoleCommand> validator,
	AdminRemovals adminRemovals, UsersAndRolesCache? usersCache = null)
{
	/// <summary>
	///   Validates <paramref name="command" />, checks <paramref name="admin" /> is a signed-in Admin whom the Tenant
	///   still assigns the Admin Role, refuses the removal of their own Admin Role, and removes the Role through the
	///   Management API.
	/// </summary>
	/// <param name="command">The User and the Role.</param>
	/// <param name="admin">The signed-in caller, from the circuit's authentication state.</param>
	/// <param name="cancellationToken">Cancels the Management API calls.</param>
	/// <returns>
	///   Success; or a failure with <c>User.IdRequired</c> or <c>Role.IdRequired</c> for an invalid command,
	///   <see cref="RoleChangeErrors.AdminRequired" /> for a caller who isn't an Admin with a User identifier, by their
	///   claims or in the Tenant, or whom the Tenant no longer has, which the Tenant check records in
	///   <see cref="AdminRemovals" />,
	///   <see cref="RoleChangeErrors.OwnAdminRemoval" /> when the caller would remove their own Admin Role, or the failed
	///   Management API call's failure, with its code and message.
	/// </returns>
	public async Task<Result> HandleAsync(RemoveRoleCommand command, ClaimsPrincipal admin,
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
		Result caller = await AdminCaller.ConfirmAsync(managementApi, adminRemovals, admin, cancellationToken).ConfigureAwait(false);
		if (caller.Failure)
		{
			return caller;
		}

		// The id must be exactly as Auth0 returns it, as the Users list gives it, for this check to find a self-removal.
		string? adminId = admin.FindFirst(ClaimTypes.NameIdentifier)?.Value;
		if (string.Equals(command.UserId, adminId, StringComparison.Ordinal))
		{
			// The command carries only the Role's id, so its name comes from the Tenant.
			Result<IReadOnlyList<RoleSummary>> roles =
				await managementApi.ListRolesAsync(cancellationToken).ConfigureAwait(false);
			if (roles.Failure)
			{
				// A failed Result always has an Error.
				ResultError error = roles.Error!;

				return Result.Fail(error.Code, error.Message);
			}

			bool isAdminRole = (roles.Value ?? []).Any(role =>
				string.Equals(role.Id, command.RoleId, StringComparison.Ordinal) &&
				string.Equals(role.Name, ApplicationConstants.AdminRole, StringComparison.Ordinal));
			if (isAdminRole)
			{
				return Result.Fail(RoleChangeErrors.OwnAdminRemoval, RoleChangeErrors.OwnAdminRemovalMessage);
			}
		}

		try
		{
			return await managementApi.RemoveRoleAsync(command.UserId, command.RoleId, cancellationToken)
				.ConfigureAwait(false);
		}
		finally
		{
			// Even a failed or interrupted call may have changed the Tenant, so the list is read again either way.
			usersCache?.Clear();
		}
	}
}
