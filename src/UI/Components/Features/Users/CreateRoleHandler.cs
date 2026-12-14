// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     CreateRoleHandler.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using System.Security.Claims;

using Domain.Abstractions;

using FluentValidation;
using FluentValidation.Results;

namespace UI.Components.Features.Users;

/// <summary>
///   Creates a Role in the Tenant, for a signed-in Admin. A name the Tenant already holds is refused here, compared
///   trimmed and ignoring case, so the refusal doesn't rely on how Auth0 answers a duplicate and a lookalike such as
///   <c>admin</c> next to <c>Admin</c> isn't created. The Tenant's Roles are read just before the creation, so two
///   creations of one name can both pass that check when they run at the same time.
/// </summary>
/// <param name="managementApi">The Management API boundary.</param>
/// <param name="validator">Validates the <see cref="CreateRoleCommand" />.</param>
/// <param name="adminAccess">
///   Confirms the caller is an Admin by their claims and in the Tenant now, and remembers a removal of their Admin
///   access it finds, so their cookie session ends.
/// </param>
/// <param name="usersCache">
///   The Users page's list, told a Role was created once the Management API call is made, so it shows what the Tenant
///   now holds.
/// </param>
public sealed class CreateRoleHandler(IManagementApi managementApi, IValidator<CreateRoleCommand> validator,
	AdminAccess adminAccess, UsersAndRolesCache usersCache)
{
	/// <summary>
	///   Validates <paramref name="command" />, checks <paramref name="admin" /> is a signed-in Admin whom the Tenant
	///   still assigns the Admin Role, refuses a name the Tenant already holds, and creates the Role through the
	///   Management API, with its name and description trimmed and a blank description left out.
	/// </summary>
	/// <param name="command">The Role's name and optional description.</param>
	/// <param name="admin">The signed-in caller, from the circuit's authentication state.</param>
	/// <param name="cancellationToken">Cancels the Management API calls.</param>
	/// <returns>
	///   The Role as the Tenant created it; or a failure, before any Management API call, with
	///   <see cref="CreateRoleErrors.NameRequired" /> for a blank name, <see cref="CreateRoleErrors.NameTooLong" /> for a
	///   trimmed name over <see cref="CreateRoleErrors.NameMaxLength" /> characters, or
	///   <see cref="CreateRoleErrors.DescriptionTooLong" /> for a trimmed description over
	///   <see cref="CreateRoleErrors.DescriptionMaxLength" /> characters; or
	///   <see cref="RoleChangeErrors.AdminRequired" /> for a caller who isn't an Admin by their claims or in the Tenant
	///   (as <see cref="AdminAccess.ConfirmRoleChangeCallerAsync" /> decides),
	///   <see cref="ManagementApiErrors.RoleAlreadyExists" /> for a name the Tenant already holds, or the failed
	///   Management API call's failure (the caller lookup, the Roles list, or the creation), with its code and message.
	/// </returns>
	/// <exception cref="ArgumentNullException">
	///   <paramref name="command" /> or <paramref name="admin" /> is null.
	/// </exception>
	public async Task<Result<RoleSummary>> HandleAsync(CreateRoleCommand command, ClaimsPrincipal admin,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(command);
		ArgumentNullException.ThrowIfNull(admin);

		ValidationResult validation = await validator.ValidateAsync(command, cancellationToken).ConfigureAwait(false);
		if (!validation.IsValid)
		{
			ValidationFailure error = validation.Errors[0];

			return Result.Fail<RoleSummary>(error.ErrorCode, error.ErrorMessage);
		}

		// The page already requires the Admin policy, but its claim can be stale, so the Tenant has the last word.
		Result caller = await adminAccess.ConfirmRoleChangeCallerAsync(admin, cancellationToken).ConfigureAwait(false);
		if (caller.Failure)
		{
			return Fail(caller);
		}

		string name = command.Name.Trim();
		Result<IReadOnlyList<RoleSummary>> roles =
			await managementApi.ListRolesAsync(cancellationToken).ConfigureAwait(false);
		if (roles.Failure)
		{
			// Without the Tenant's Roles the name can't be shown to be free, so nothing is created.
			return Fail(roles);
		}

		bool taken = (roles.Value ?? []).Any(role =>
			string.Equals(role.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
		if (taken)
		{
			return Result.Fail<RoleSummary>(ManagementApiErrors.RoleAlreadyExists,
				ManagementApiErrors.RoleAlreadyExistsMessage);
		}

		string? description = string.IsNullOrWhiteSpace(command.Description) ? null : command.Description.Trim();
		try
		{
			return await managementApi.CreateRoleAsync(name, description, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			// Even a failed or interrupted call may have created the Role, so the list is read again either way.
			usersCache.RoleChanged();
		}
	}

	private static Result<RoleSummary> Fail(Result failed)
	{
		// Only called for a failed Result, and a failed Result always has an Error.
		ResultError error = failed.Error!;

		return Result.Fail<RoleSummary>(error.Code, error.Message);
	}
}
