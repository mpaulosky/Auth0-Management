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
///   Removes a Role from a User for a signed-in Admin, but never the Admin's own Admin Role, so the Tenant always keeps
///   an Admin.
/// </summary>
/// <param name="managementApi">The Management API boundary.</param>
/// <param name="validator">Validates the <see cref="RemoveRoleCommand" />.</param>
public sealed class RemoveRoleHandler(IManagementApi managementApi, IValidator<RemoveRoleCommand> validator)
{
	/// <summary>
	///   Validates <paramref name="command" />, checks <paramref name="admin" /> is a signed-in Admin, refuses the
	///   removal of their own Admin Role, and removes the Role through the Management API.
	/// </summary>
	/// <param name="command">The User and the Role.</param>
	/// <param name="admin">The signed-in caller, from the circuit's authentication state.</param>
	/// <param name="cancellationToken">Cancels the Management API calls.</param>
	/// <returns>
	///   Success; or a failure with <c>User.IdRequired</c> or <c>Role.IdRequired</c> for an invalid command,
	///   <see cref="RoleChangeErrors.AdminRequired" /> for a caller who isn't an Admin with a User identifier,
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

		// The page already requires the Admin policy; this guards the handler for any other caller.
		string? adminId = admin.FindFirst(ClaimTypes.NameIdentifier)?.Value;
		if (admin.Identity?.IsAuthenticated != true || !admin.IsInRole(ApplicationConstants.AdminRole) ||
			string.IsNullOrWhiteSpace(adminId))
		{
			return Result.Fail(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage);
		}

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

		return await managementApi.RemoveRoleAsync(command.UserId, command.RoleId, cancellationToken)
			.ConfigureAwait(false);
	}
}
