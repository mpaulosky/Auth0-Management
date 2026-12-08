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
///   When each User's Admin access was last found removed, so a cookie session that signed in at or before that removal
///   ends at once on its next request, without another Management API call. Revalidation records a removal when the
///   Admin Role is no longer theirs in the Tenant or the check failed with <c>ManagementApi.Forbidden</c>; the caller
///   check of a Role change records one when the Tenant no longer assigns them the Admin Role, no longer has them, or
///   the lookup of their Roles failed with <c>ManagementApi.Forbidden</c>.
/// </summary>
/// <remarks>
///   A deliberate app-wide singleton: an open circuit's revalidation, the request-time check and a Role change's
///   caller check write to it, and every request reads it, so it's thread-safe. A removal is kept until the app
///   restarts, even after the User signs in again, so an older copy of their cookie stays refused while a session that
///   signed in after the removal is checked as usual. It lives only in memory; after an app restart the request-time
///   check's Interval catches a removal.
/// </remarks>
/// <param name="timeProvider">The clock the time of a removal comes from.</param>
public sealed class AdminRemovals(TimeProvider timeProvider)
{
	private readonly ConcurrentDictionary<string, DateTimeOffset> _removedAt = new(StringComparer.Ordinal);

	/// <summary>
	///   Remembers that revalidation, or the caller check of a Role change, found the User's Admin access removed now,
	///   or its lookup of their Roles failed with <c>ManagementApi.Forbidden</c>, keeping the later of this and any
	///   earlier removal.
	/// </summary>
	/// <param name="userId">The User's identifier.</param>
	public void Remember(string userId)
	{
		ArgumentException.ThrowIfNullOrEmpty(userId);

		DateTimeOffset now = timeProvider.GetUtcNow();
		_removedAt.AddOrUpdate(userId, now, (_, removedAt) => removedAt > now ? removedAt : now);
	}

	/// <summary>
	///   Checks whether a removal of the User's Admin access is remembered.
	/// </summary>
	/// <param name="userId">The User's identifier.</param>
	/// <returns>
	///   <see langword="true" /> when revalidation, in a circuit or on a request, or the caller check of a Role change
	///   found the User's Admin access removed since the app started, whether the Admin Role is no longer theirs, the
	///   Tenant no longer has them, or revalidation or the caller check's lookup of their Roles failed with
	///   <c>ManagementApi.Forbidden</c>.
	/// </returns>
	public bool Contains(string userId)
	{
		ArgumentException.ThrowIfNullOrEmpty(userId);

		return _removedAt.ContainsKey(userId);
	}

	/// <summary>
	///   Checks whether the User's latest remembered removal came at or after a session's sign-in.
	/// </summary>
	/// <param name="userId">The User's identifier.</param>
	/// <param name="signedInAt">
	///   When the session signed in, or <see langword="null" /> when it isn't known, which counts as before any removal.
	/// </param>
	/// <returns>
	///   <see langword="true" /> when a removal is remembered for the User and the session signed in at or before it,
	///   or its sign-in time isn't known.
	/// </returns>
	public bool IsRemovedSince(string userId, DateTimeOffset? signedInAt)
	{
		ArgumentException.ThrowIfNullOrEmpty(userId);

		return _removedAt.TryGetValue(userId, out DateTimeOffset removedAt) &&
			(signedInAt is not { } signedIn || signedIn <= removedAt);
	}
}
