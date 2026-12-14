// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UpdateProfileFieldsHandler.cs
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
///   Changes a User's Profile Fields in the Tenant, for a signed-in Admin. Only the fields the command sets are sent,
///   so the others keep their values in Auth0; nothing but the six Profile Fields can be sent at all.
/// </summary>
/// <param name="managementApi">The Management API boundary.</param>
/// <param name="validator">Validates the <see cref="UpdateProfileFieldsCommand" />.</param>
/// <param name="adminAccess">
///   Confirms the caller is an Admin by their claims and in the Tenant now, and remembers a removal of their Admin
///   access it finds, so their cookie session ends.
/// </param>
/// <param name="usersCache">
///   The Users page's list, told the User may have changed once the Management API call is made, so it shows their
///   name and email as the Tenant now holds them.
/// </param>
public sealed class UpdateProfileFieldsHandler(IManagementApi managementApi,
	IValidator<UpdateProfileFieldsCommand> validator, AdminAccess adminAccess, UsersAndRolesCache usersCache)
{
	/// <summary>
	///   Validates <paramref name="command" />, checks <paramref name="admin" /> is a signed-in Admin whom the Tenant
	///   still assigns the Admin Role, and only then updates the User through the Management API, sending each field
	///   the command sets as it is and leaving out each one that is null or blank.
	/// </summary>
	/// <param name="command">The User and the Profile Fields to change.</param>
	/// <param name="admin">The signed-in caller, from the circuit's authentication state.</param>
	/// <param name="cancellationToken">Cancels the Management API calls.</param>
	/// <returns>
	///   Success; or a failure with one of <see cref="ProfileFieldErrors" />' codes for an invalid command, before any
	///   Management API call, <see cref="RoleChangeErrors.AdminRequired" /> for a caller who isn't an Admin by their
	///   claims or in the Tenant (as <see cref="AdminAccess.ConfirmRoleChangeCallerAsync" /> decides), or the failed
	///   Management API call's failure (the caller lookup or the update, such as
	///   <see cref="ManagementApiErrors.FieldNotEditable" />), with its code and message.
	/// </returns>
	/// <exception cref="ArgumentNullException">
	///   <paramref name="command" /> or <paramref name="admin" /> is null.
	/// </exception>
	public async Task<Result> HandleAsync(UpdateProfileFieldsCommand command, ClaimsPrincipal admin,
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

		ProfileFields fields = new(Sent(command.Name), Sent(command.GivenName), Sent(command.FamilyName),
			Sent(command.Nickname), Sent(command.Picture), Sent(command.Email));
		try
		{
			return await managementApi.UpdateProfileFieldsAsync(command.UserId, fields, cancellationToken)
				.ConfigureAwait(false);
		}
		finally
		{
			// Even a failed or interrupted call may have changed the User, so the list is read again either way.
			usersCache.RoleChanged();
		}
	}

	// A blank field would clear the User's value in Auth0, so it's left out like a null one.
	private static string? Sent(string? value)
	{
		return string.IsNullOrWhiteSpace(value) ? null : value;
	}
}
