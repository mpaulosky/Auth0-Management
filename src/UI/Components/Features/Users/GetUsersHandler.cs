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
///   Lists every User of the Tenant with the names of their Roles, and every Role of the Tenant, for the Users page.
/// </summary>
/// <remarks>
///   It looks up each Role's Users rather than each User's Roles, so a load takes two Management API calls
///   plus one per Role, however many Users the Tenant has. Each call may take several paged requests.
/// </remarks>
/// <param name="managementApi">The Management API boundary.</param>
/// <param name="usersCache">
///   Keeps the result for <see cref="UsersAndRolesCache.Duration" />, shared by every Admin; without it, each call
///   reads the Tenant.
/// </param>
public sealed class GetUsersHandler(IManagementApi managementApi, UsersAndRolesCache? usersCache = null)
{
	/// <summary>
	///   Lists every User, in the order the Management API returns them, each with their Role names sorted by name, and
	///   every Role, sorted by name.
	/// </summary>
	/// <param name="query">The query, which carries nothing.</param>
	/// <param name="cancellationToken">
	///   Cancels the Management API calls, or with the cache, only this caller's wait for the shared load.
	/// </param>
	/// <returns>
	///   Every User with their Roles and every Role, including one no one holds, or the first failed Management API call's failure, with its code and message.
	///   A User holding a Role but missing from the Users list, such as one past Auth0's 1,000-User limit, is left out.
	///   With the cache, a successful result up to <see cref="UsersAndRolesCache.Duration" /> old.
	/// </returns>
	public Task<Result<UsersAndRoles>> HandleAsync(GetUsersQuery query, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(query);

		return usersCache is null
			? LoadAsync(cancellationToken)
			: usersCache.GetOrLoadAsync(LoadAsync, cancellationToken);
	}

	private async Task<Result<UsersAndRoles>> LoadAsync(CancellationToken cancellationToken)
	{
		Result<IReadOnlyList<UserSummary>> users =
			await managementApi.ListUsersAsync(cancellationToken).ConfigureAwait(false);
		if (users.Failure)
		{
			return Fail(users);
		}

		IReadOnlyList<UserSummary> userList = users.Value ?? [];

		Result<IReadOnlyList<RoleSummary>> roles =
			await managementApi.ListRolesAsync(cancellationToken).ConfigureAwait(false);
		if (roles.Failure)
		{
			return Fail(roles);
		}

		IReadOnlyList<RoleSummary> roleList = roles.Value ?? [];

		Dictionary<string, SortedSet<string>> roleNamesByUserId = new(StringComparer.Ordinal);
		foreach (UserSummary user in userList)
		{
			roleNamesByUserId.TryAdd(user.Id, new SortedSet<string>(StringComparer.Ordinal));
		}

		// One call per Role, one after another, so a Tenant with many Roles doesn't burst past the rate limit.
		foreach (RoleSummary role in roleList)
		{
			Result<IReadOnlyList<UserSummary>> members =
				await managementApi.ListRoleMembersAsync(role.Id, cancellationToken).ConfigureAwait(false);
			if (members.Failure)
			{
				return Fail(members);
			}

			IReadOnlyList<UserSummary> memberList = members.Value ?? [];

			foreach (UserSummary member in memberList)
			{
				if (roleNamesByUserId.TryGetValue(member.Id, out SortedSet<string>? roleNames))
				{
					roleNames.Add(role.Name);
				}
			}
		}

		return Result.Ok(new UsersAndRoles(
			[.. userList.Select(user => new UserWithRoles(user.Id, user.Name, user.Email, [.. roleNamesByUserId[user.Id]]))],
			[.. roleList.OrderBy(role => role.Name, StringComparer.Ordinal)]));
	}

	private static Result<UsersAndRoles> Fail(Result failed)
	{
		// Only called for a failed Result, and a failed Result always has an Error.
		ResultError error = failed.Error!;

		return Result.Fail<UsersAndRoles>(error.Code, error.Message);
	}
}
