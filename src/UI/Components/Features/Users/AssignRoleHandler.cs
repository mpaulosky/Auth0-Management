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
using Domain.Constants;

using FluentValidation;
using FluentValidation.Results;

namespace UI.Components.Features.Users;

/// <summary>
///   Assigns a Role to a User for a signed-in Admin.
/// </summary>
/// <param name="managementApi">The Management API boundary.</param>
/// <param name="validator">Validates the <see cref="AssignRoleCommand" />.</param>
public sealed class AssignRoleHandler(IManagementApi managementApi, IValidator<AssignRoleCommand> validator)
{
	/// <summary>
	///   Validates <paramref name="command" />, checks <paramref name="admin" /> is a signed-in Admin, and assigns the
	///   Role through the Management API.
	/// </summary>
	/// <param name="command">The User and the Role.</param>
	/// <param name="admin">The signed-in caller, from the circuit's authentication state.</param>
	/// <param name="cancellationToken">Cancels the Management API call.</param>
	/// <returns>
	///   Success; or a failure with <c>User.IdRequired</c> or <c>Role.IdRequired</c> for an invalid command,
	///   <see cref="RoleChangeErrors.AdminRequired" /> for a caller who isn't an Admin with a User identifier, or the
	///   Management API's failure, with its code and message.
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

		// The page already requires the Admin policy; this guards the handler for any other caller.
		if (!IsAdmin(admin))
		{
			return Result.Fail(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage);
		}

		return await managementApi.AssignRoleAsync(command.UserId, command.RoleId, cancellationToken)
			.ConfigureAwait(false);
	}

	private static bool IsAdmin(ClaimsPrincipal admin) =>
		admin.Identity?.IsAuthenticated == true &&
		admin.IsInRole(ApplicationConstants.AdminRole) &&
		!string.IsNullOrWhiteSpace(admin.FindFirst(ClaimTypes.NameIdentifier)?.Value);
}
