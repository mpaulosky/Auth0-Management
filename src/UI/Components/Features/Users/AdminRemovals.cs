// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminRemovals.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

using System.Collections.Concurrent;

namespace UI.Components.Features.Users;

/// <summary>
///   The identifiers of Users whose Admin access revalidation removed, because the Admin Role is no longer theirs in the
///   Tenant or because the check failed with <c>ManagementApi.Forbidden</c>, so their next request ends the cookie
///   session at once, without another Management API call.
/// </summary>
/// <remarks>
///   A deliberate app-wide singleton: both an open circuit's revalidation and the request-time check write to it, and
///   every request reads it, so it's thread-safe. It lives only in memory; after an app restart the request-time check's Interval catches a removal.
/// </remarks>
public sealed class AdminRemovals
{
	private readonly ConcurrentDictionary<string, byte> _userIds = new(StringComparer.Ordinal);

	/// <summary>
	///   Remembers that revalidation removed the User's Admin access.
	/// </summary>
	/// <param name="userId">The User's identifier.</param>
	public void Remember(string userId)
	{
		ArgumentException.ThrowIfNullOrEmpty(userId);

		_userIds[userId] = 0;
	}

	/// <summary>
	///   Forgets the User's remembered removal, when they sign in again with the Roles Auth0 gives them then.
	/// </summary>
	/// <param name="userId">The User's identifier.</param>
	public void Forget(string userId)
	{
		ArgumentException.ThrowIfNullOrEmpty(userId);

		_userIds.TryRemove(userId, out _);
	}

	/// <summary>
	///   Checks whether the User's removal is remembered.
	/// </summary>
	/// <param name="userId">The User's identifier.</param>
	/// <returns>
	///   <see langword="true" /> when revalidation, in a circuit or on a request, removed the User's Admin access since
	///   they signed in, whether the Admin Role is no longer theirs or the check failed with
	///   <c>ManagementApi.Forbidden</c>.
	/// </returns>
	public bool Contains(string userId)
	{
		ArgumentException.ThrowIfNullOrEmpty(userId);

		return _userIds.ContainsKey(userId);
	}
}
