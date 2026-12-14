// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     GetProfileFieldsHandler.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using Domain.Abstractions;

namespace UI.Components.Features.Users;

/// <summary>
///   Reads one User's Profile Fields from the Tenant, for the Edit Profile Fields page. It reads the Tenant each
///   time, never <see cref="UsersAndRolesCache" />, so the page starts from what Auth0 holds now.
/// </summary>
/// <param name="managementApi">The Management API boundary.</param>
public sealed class GetProfileFieldsHandler(IManagementApi managementApi)
{
	/// <summary>
	///   Reads the Profile Fields of the User <paramref name="query" /> names.
	/// </summary>
	/// <param name="query">The User's identifier.</param>
	/// <param name="cancellationToken">Cancels the Management API call.</param>
	/// <returns>
	///   The User's six Profile Fields, <see langword="null" /> where they have none; or a failure with
	///   <see cref="ProfileFieldErrors.UserIdRequired" /> for a blank identifier, before any Management API call, or the
	///   failed call's failure, such as <see cref="ManagementApiErrors.UserNotFound" />, with its code and message.
	/// </returns>
	/// <exception cref="ArgumentNullException"><paramref name="query" /> is null.</exception>
	public async Task<Result<ProfileFields>> HandleAsync(GetProfileFieldsQuery query,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(query);

		if (string.IsNullOrWhiteSpace(query.UserId))
		{
			return Result.Fail<ProfileFields>(ProfileFieldErrors.UserIdRequired,
				ProfileFieldErrors.UserIdRequiredMessage);
		}

		return await managementApi.GetProfileFieldsAsync(query.UserId, cancellationToken).ConfigureAwait(false);
	}
}
