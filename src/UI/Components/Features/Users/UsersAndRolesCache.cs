// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersAndRolesCache.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using Domain.Abstractions;

namespace UI.Components.Features.Users;

/// <summary>
///   Loads the Users page's list of Users with their Roles, and every Role, from the Tenant, and keeps it in memory for
///   <see cref="Duration" />, so a repeat visit makes no Management API call for the list. A Role change, a Role
///   creation and a change to a User's Profile Fields each call <see cref="RoleChanged" />, so the next visit reads
///   the Tenant as the change left it.
/// </summary>
/// <remarks>
///   A deliberate app-wide singleton: the list is the same for every Admin, so one copy serves them all, and it's
///   thread-safe. Only a successful result is kept. Visits that miss at the same time share one load. It holds the
///   list only: every check of whether someone is still an Admin reads the Tenant, never this cache. The kept result's
///   age is elapsed time, so moving the wall clock neither keeps it longer nor drops it sooner. A load looks up each
///   Role's Users rather than each User's Roles, so it takes two Management API calls plus one per Role, however many
///   Users the Tenant has; each call may take several paged requests.
/// </remarks>
/// <param name="managementApi">The Management API boundary the list is loaded from.</param>
/// <param name="timeProvider">The clock the age of the kept result comes from.</param>
/// <param name="logger">
///   Logs an exception the load throws, which no one else may see, since the load runs on after every caller stops
///   waiting.
/// </param>
public sealed partial class UsersAndRolesCache(
	IManagementApi managementApi, TimeProvider timeProvider, ILogger<UsersAndRolesCache> logger)
{
	private readonly Lock _lock = new();

	private Kept? _kept;

	private Task<Result<UsersAndRoles>>? _loading;

	// Bumped by RoleChanged(), so a load that started before it is neither kept nor joined after it.
	private long _generation;

	/// <summary>
	///   How long a successful result is kept: 30 seconds.
	/// </summary>
	public static TimeSpan Duration { get; } = TimeSpan.FromSeconds(30);

	/// <summary>
	///   Returns the kept result while it's younger than <see cref="Duration" />, or else joins the load already
	///   running or starts one.
	/// </summary>
	/// <param name="cancellationToken">
	///   Ends only this caller's wait. The load gets <see cref="CancellationToken.None" />, since other callers may be
	///   waiting on it, and it finishes even when every caller has stopped waiting.
	/// </param>
	/// <returns>
	///   Every User, in the order the Management API returns them, each with their Role names sorted by name, and every
	///   Role, sorted by name, including one no one holds. A User holding a Role but missing from the Users list, such as
	///   one past Auth0's 1,000-User limit, is left out. Or the first failed Management API call's failure, with its code
	///   and message; a failed result, or the load's exception, goes to the callers that waited on it and isn't kept.
	/// </returns>
	/// <exception cref="OperationCanceledException">
	///   <paramref name="cancellationToken" /> was cancelled before the result was ready.
	/// </exception>
	public async Task<Result<UsersAndRoles>> GetAsync(CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		Task<Result<UsersAndRoles>> loading;
		TaskCompletionSource<Result<UsersAndRoles>>? started = null;
		long generation;
		lock (_lock)
		{
			if (_kept is { } kept && timeProvider.GetElapsedTime(kept.LoadedAt) < Duration)
			{
				return kept.Result;
			}

			generation = _generation;
			if (_loading is null)
			{
				started = new TaskCompletionSource<Result<UsersAndRoles>>(
					TaskCreationOptions.RunContinuationsAsynchronously);
				_loading = started.Task;
			}

			loading = _loading;
		}

		if (started is not null)
		{
			// Not awaited here, so this caller's cancellation ends only its own wait below.
			_ = RunLoadAsync(started, generation);
		}

		return await loading.WaitAsync(cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	///   Says a Role was created, assigned or removed, or a User's Profile Fields were changed, or may have been: it
	///   drops the kept result and detaches any
	///   load that's running, so the next call reads the Tenant again and no result read before the change replaces the
	///   list after it. Callers already waiting on a detached load still get its result.
	/// </summary>
	public void RoleChanged()
	{
		lock (_lock)
		{
			_generation++;
			_kept = null;
			_loading = null;
		}
	}

	private async Task RunLoadAsync(TaskCompletionSource<Result<UsersAndRoles>> started, long generation)
	{
		Result<UsersAndRoles> result;
		try
		{
			result = await LoadAsync(CancellationToken.None).ConfigureAwait(false);
		}
#pragma warning disable CA1031 // Whatever the load throws is handed to the callers waiting on it, who rethrow it.
		catch (Exception exception)
#pragma warning restore CA1031
		{
			LogLoadFailed(exception);
			Finish(generation, null);
			started.SetException(exception);

			return;
		}

		Finish(generation, result);
		started.SetResult(result);
	}

	private void Finish(long generation, Result<UsersAndRoles>? result)
	{
		lock (_lock)
		{
			if (generation != _generation)
			{
				return;
			}

			_loading = null;
			if (result is { Success: true })
			{
				_kept = new Kept(result, timeProvider.GetTimestamp());
			}
		}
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

	[LoggerMessage(Level = LogLevel.Error, Message = "Loading the Users and Roles for the Users page failed")]
	private partial void LogLoadFailed(Exception exception);

	// LoadedAt is a TimeProvider timestamp, not a wall-clock time.
	private sealed record Kept(Result<UsersAndRoles> Result, long LoadedAt);
}
