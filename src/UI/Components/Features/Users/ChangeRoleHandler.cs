// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ChangeRoleHandler.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using FluentValidation;
using FluentValidation.Results;

namespace UI.Components.Features.Users;

/// <summary>
///   Assigns a Role to a User or removes it from them, for a signed-in Admin. A removal has two guards that keep the
///   Tenant an Admin: an Admin can't remove their own Admin Role, and no one can remove the Admin Role from a User when
///   no other User holds it. The second guard reads the Users who hold the Role just before the removal, so two
///   removals can both pass it whenever one's check of those Users runs before the other's removal lands in the Tenant.
/// </summary>
/// <param name="managementApi">The Management API boundary.</param>
/// <param name="validator">Validates the <see cref="ChangeRoleCommand" />.</param>
/// <param name="adminAccess">
///   Confirms the caller is an Admin by their claims and in the Tenant now, and remembers a removal of their Admin
///   access it finds, so their cookie session ends.
/// </param>
/// <param name="usersCache">
///   The Users page's list, told a Role changed once the Management API call is made, so it shows what the Tenant now
///   holds.
/// </param>
public sealed class ChangeRoleHandler(IManagementApi managementApi, IValidator<ChangeRoleCommand> validator,
	AdminAccess adminAccess, UsersAndRolesCache usersCache)
{
	/// <summary>
	///   Validates <paramref name="command" />, checks <paramref name="admin" /> is a signed-in Admin whom the Tenant
	///   still assigns the Admin Role, and assigns or removes the Role through the Management API. A removal first looks
	///   the Role up in the Tenant and refuses the removal of the Admin's own Admin Role or of the Admin Role from the
	///   last User who holds it.
	/// </summary>
	/// <param name="command">The User, the Role and whether it's assigned or removed.</param>
	/// <param name="admin">The signed-in caller, from the circuit's authentication state.</param>
	/// <param name="cancellationToken">Cancels the Management API calls.</param>
	/// <returns>
	///   Success; or a failure with <c>User.IdRequired</c> or <c>Role.IdRequired</c> for an invalid command,
	///   <see cref="RoleChangeErrors.AdminRequired" /> for a caller who isn't an Admin with a User identifier, by their
	///   claims, or whom the Tenant no longer assigns the Admin Role or no longer has (<see cref="AdminAccess" />
	///   records these two Tenant cases in <see cref="AdminRemovals" />), <c>ManagementApi.Forbidden</c> with its code
	///   and message when the lookup of the caller's Roles is forbidden (also recorded there); on removal only,
	///   <see cref="RoleChangeErrors.OwnAdminRemoval" /> when the caller would remove their own Admin Role or
	///   <see cref="RoleChangeErrors.LastAdminRemoval" /> when no other User with a non-blank id holds the Admin Role;
	///   or the failed Management API call's failure (the caller lookup, on removal the Role or Role's Users lookup, or
	///   the assignment or removal), with its code and message.
	/// </returns>
	/// <exception cref="ArgumentNullException">
	///   <paramref name="command" /> or <paramref name="admin" /> is null.
	/// </exception>
	/// <exception cref="ArgumentOutOfRangeException">
	///   The command's <see cref="ChangeRoleCommand.Change" /> isn't a defined <see cref="RoleChange" />.
	/// </exception>
	public async Task<Result> HandleAsync(ChangeRoleCommand command, ClaimsPrincipal admin,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(command);
		ArgumentNullException.ThrowIfNull(admin);
		if (!Enum.IsDefined(command.Change))
		{
			throw new ArgumentOutOfRangeException(nameof(command), command.Change, "The Role change isn't defined.");
		}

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

		// Assigning a Role can't leave the Tenant without an Admin, so only a removal is guarded.
		if (command.Change == RoleChange.Remove)
		{
			Result guard = await GuardAdminRoleRemovalAsync(command, admin, cancellationToken).ConfigureAwait(false);
			if (guard.Failure)
			{
				return guard;
			}
		}

		try
		{
			// Each value names its own call, so only a guarded removal ever reaches RemoveRoleAsync.
			return command.Change switch
			{
				RoleChange.Assign => await managementApi
					.AssignRoleAsync(command.UserId, command.RoleId, cancellationToken).ConfigureAwait(false),
				RoleChange.Remove => await managementApi
					.RemoveRoleAsync(command.UserId, command.RoleId, cancellationToken).ConfigureAwait(false),
				// Only here because a switch over an enum must be exhaustive: the up-front Enum.IsDefined check has
				// already rejected an undefined Role change, before any Management API call, so this arm never runs.
				_ => throw new ArgumentOutOfRangeException(nameof(command), command.Change,
					"The Role change isn't defined."),
			};
		}
		finally
		{
			// Even a failed or interrupted call may have changed the Tenant, so the list is read again either way.
			usersCache.RoleChanged();
		}
	}

	/// <summary>
	///   For the Admin Role only, refuses an Admin's removal of their own Admin Role and the removal of the Admin Role
	///   from the last User who holds it.
	/// </summary>
	/// <param name="command">The removal.</param>
	/// <param name="admin">The signed-in caller.</param>
	/// <param name="cancellationToken">Cancels the Management API calls.</param>
	/// <returns>
	///   Success when the Role isn't the Admin Role or another User still holds it; or a failure with
	///   <see cref="RoleChangeErrors.OwnAdminRemoval" /> when the caller would remove their own Admin Role,
	///   <see cref="RoleChangeErrors.LastAdminRemoval" /> when no other User with a non-blank id holds the Admin Role, or
	///   the failed Management API call's failure (the Role or Role's Users lookup), with its code and message.
	/// </returns>
	private async Task<Result> GuardAdminRoleRemovalAsync(ChangeRoleCommand command, ClaimsPrincipal admin,
		CancellationToken cancellationToken)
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
		if (!isAdminRole)
		{
			return Result.Ok();
		}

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
