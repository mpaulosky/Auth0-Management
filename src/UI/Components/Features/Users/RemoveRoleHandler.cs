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
///   Removes a Role from a User for a signed-in Admin. Two guards keep the Tenant an Admin: an Admin can't remove their
///   own Admin Role, and no one can remove the Admin Role from a User when no other User holds it. The second guard
///   reads the Users who hold the Role just before the removal, so two removals can both pass it whenever one's
///   check of those Users runs before the other's removal lands in the Tenant.
/// </summary>
/// <param name="managementApi">The Management API boundary.</param>
/// <param name="validator">Validates the <see cref="RemoveRoleCommand" />.</param>
/// <param name="adminRemovals">
///   Where the caller check records a caller whom the Tenant no longer has as an Admin, or whose Roles lookup fails
///   with <c>ManagementApi.Forbidden</c>, so their cookie session ends.
/// </param>
/// <param name="logger">
///   Passed to the caller check, which logs an Error when the lookup of the caller's Roles fails with
///   <c>ManagementApi.Forbidden</c>, so a scope the Machine to Machine application has lost doesn't go unnoticed.
/// </param>
/// <param name="usersCache">
///   The Users page's cache, cleared once the Management API call is made, so the list shows what the Tenant now holds.
/// </param>
public sealed class RemoveRoleHandler(IManagementApi managementApi, IValidator<RemoveRoleCommand> validator,
	AdminRemovals adminRemovals, ILogger<RemoveRoleHandler> logger, UsersAndRolesCache? usersCache = null)
{
	/// <summary>
	///   Validates <paramref name="command" />, checks <paramref name="admin" /> is a signed-in Admin whom the Tenant
	///   still assigns the Admin Role, looks the Role up in the Tenant, refuses the removal of the Admin's own Admin Role
	///   or of the Admin Role from the last User who holds it, and removes the Role through the Management API.
	/// </summary>
	/// <param name="command">The User and the Role.</param>
	/// <param name="admin">The signed-in caller, from the circuit's authentication state.</param>
	/// <param name="cancellationToken">Cancels the Management API calls.</param>
	/// <returns>
	///   Success; or a failure with <c>User.IdRequired</c> or <c>Role.IdRequired</c> for an invalid command,
	///   <see cref="RoleChangeErrors.AdminRequired" /> for a caller who isn't an Admin with a User identifier, by their
	///   claims, or whom the Tenant no longer assigns the Admin Role or no longer has (these two Tenant cases are
	///   recorded in <see cref="AdminRemovals" />), <c>ManagementApi.Forbidden</c> with its code and message when the
	///   lookup of the caller's Roles is forbidden (also recorded in <see cref="AdminRemovals" />),
	///   <see cref="RoleChangeErrors.OwnAdminRemoval" /> when the caller would remove their own Admin Role,
	///   <see cref="RoleChangeErrors.LastAdminRemoval" /> when no other User with a non-blank id holds the Admin Role, or
	///   the failed Management API call's failure (the caller, Role or Role's Users lookup, or the removal), with its
	///   code and message.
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
		Result caller = await AdminCaller.ConfirmAsync(managementApi, adminRemovals, logger,
			admin, cancellationToken).ConfigureAwait(false);
		if (caller.Failure)
		{
			return caller;
		}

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
			Result guard = await GuardAdminRoleRemovalAsync(command, admin, cancellationToken).ConfigureAwait(false);
			if (guard.Failure)
			{
				return guard;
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

	// Refuses an Admin's removal of their own Admin Role, and the removal of the Admin Role from the last User who
	// holds it.
	private async Task<Result> GuardAdminRoleRemovalAsync(RemoveRoleCommand command, ClaimsPrincipal admin,
		CancellationToken cancellationToken)
	{
		// The id must be exactly as Auth0 returns it, as the Users list gives it, for this check to find a self-removal.
		string? adminId = admin.FindFirst(ClaimTypes.NameIdentifier)?.Value;
		if (string.Equals(command.UserId, adminId, StringComparison.Ordinal))
		{
			return Result.Fail(RoleChangeErrors.OwnAdminRemoval, RoleChangeErrors.OwnAdminRemovalMessage);
		}

		// The caller's own check can be stale, or another removal can be in flight, so the Users who hold the Role
		// in the Tenant decide whether anyone would keep it. That narrows the window without closing it: a removal whose
		// check of those Users ran before this one's removal lands can still pass too.
		Result<IReadOnlyList<UserSummary>> members =
			await managementApi.ListRoleMembersAsync(command.RoleId, cancellationToken).ConfigureAwait(false);
		if (members.Failure)
		{
			// A failed Result always has an Error.
			ResultError error = members.Error!;

			return Result.Fail(error.Code, error.Message);
		}

		// A User without an id can't be shown to hold the Role, so it doesn't count: the guard fails closed.
		bool anotherMember = (members.Value ?? []).Any(member =>
			!string.IsNullOrWhiteSpace(member.Id) &&
			!string.Equals(member.Id, command.UserId, StringComparison.Ordinal));

		return anotherMember
			? Result.Ok()
			: Result.Fail(RoleChangeErrors.LastAdminRemoval, RoleChangeErrors.LastAdminRemovalMessage);
	}
}
