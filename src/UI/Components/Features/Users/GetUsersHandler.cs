// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     GetUsersHandler.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using Domain.Abstractions;

namespace UI.Components.Features.Users;

/// <summary>
///   Lists every User of the Tenant with the names of their Roles, and every Role of the Tenant, for the Users page,
///   from <see cref="UsersAndRolesCache" />.
/// </summary>
/// <param name="usersCache">Loads the list and keeps it for every Admin.</param>
public sealed class GetUsersHandler(UsersAndRolesCache usersCache)
{
	/// <summary>
	///   Lists every User with their Roles and every Role, as <see cref="UsersAndRolesCache.GetAsync" /> describes.
	/// </summary>
	/// <param name="query">The query, which carries nothing.</param>
	/// <param name="cancellationToken">Ends only this caller's wait for the shared load.</param>
	/// <returns>
	///   Every User with their Roles and every Role, up to <see cref="UsersAndRolesCache.Duration" /> old, or the first
	///   failed Management API call's failure, with its code and message.
	/// </returns>
	public Task<Result<UsersAndRoles>> HandleAsync(GetUsersQuery query, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(query);

		return usersCache.GetAsync(cancellationToken);
	}
}
