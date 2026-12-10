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
///   Keeps the Users page's list of Users with their Roles, and every Role, in memory for <see cref="Duration" />, so
///   a repeat visit makes no Management API call for the list.
/// </summary>
/// <remarks>
///   A deliberate app-wide singleton: the list is the same for every Admin, so one copy serves them all, and it's
///   thread-safe. Only a successful result is kept. Visits that miss at the same time share one load. It holds the
///   list only: every check of whether someone is still an Admin reads the Tenant, never this cache. The kept result's
///   age is elapsed time, so moving the wall clock neither keeps it longer nor drops it sooner.
/// </remarks>
/// <param name="timeProvider">The clock the age of the kept result comes from.</param>
/// <param name="logger">
///   Logs an exception the load throws, which no one else may see, since the load runs on after every caller stops
///   waiting.
/// </param>
public sealed partial class UsersAndRolesCache(TimeProvider timeProvider, ILogger<UsersAndRolesCache> logger)
{
	private readonly Lock _lock = new();

	private Kept? _kept;

	private Task<Result<UsersAndRoles>>? _loading;

	// Bumped by Clear(), so a load that started before it is neither kept nor joined after it.
	private long _generation;

	/// <summary>
	///   How long a successful result is kept: 30 seconds.
	/// </summary>
	public static TimeSpan Duration { get; } = TimeSpan.FromSeconds(30);

	/// <summary>
	///   Returns the kept result while it's younger than <see cref="Duration" />, or else joins the load already
	///   running or starts one.
	/// </summary>
	/// <param name="load">Reads the Users and Roles from the Management API.</param>
	/// <param name="cancellationToken">
	///   Ends only this caller's wait. The load gets <see cref="CancellationToken.None" />, since other callers may be
	///   waiting on it, and it finishes even when every caller has stopped waiting.
	/// </param>
	/// <returns>
	///   The kept or loaded result; a failed result, or the load's exception, goes to the callers that waited on it and
	///   isn't kept.
	/// </returns>
	/// <exception cref="OperationCanceledException">
	///   <paramref name="cancellationToken" /> was cancelled before the result was ready.
	/// </exception>
	public async Task<Result<UsersAndRoles>> GetOrLoadAsync(
		Func<CancellationToken, Task<Result<UsersAndRoles>>> load, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(load);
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
			_ = LoadAsync(load, started, generation);
		}

		return await loading.WaitAsync(cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	///   Drops the kept result and detaches any load that's running, so the next call loads again and no result read
	///   before a Role change replaces the list after it. Callers already waiting on a detached load still get its
	///   result.
	/// </summary>
	public void Clear()
	{
		lock (_lock)
		{
			_generation++;
			_kept = null;
			_loading = null;
		}
	}

	private async Task LoadAsync(Func<CancellationToken, Task<Result<UsersAndRoles>>> load,
		TaskCompletionSource<Result<UsersAndRoles>> started, long generation)
	{
		Result<UsersAndRoles> result;
		try
		{
			result = await load(CancellationToken.None).ConfigureAwait(false);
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

	[LoggerMessage(Level = LogLevel.Error, Message = "Loading the Users and Roles for the Users page failed")]
	private partial void LogLoadFailed(Exception exception);

	// LoadedAt is a TimeProvider timestamp, not a wall-clock time.
	private sealed record Kept(Result<UsersAndRoles> Result, long LoadedAt);
}
