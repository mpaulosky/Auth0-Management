// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersAndRolesCacheTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Unit
// =============================================

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

using Domain.Abstractions;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using UI.Components.Features.Users;

using TestContext = Xunit.TestContext;

namespace UI.Tests.Unit.Components.Features.Users;

public class UsersAndRolesCacheTests
{
	private static readonly DateTimeOffset s_now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

	private readonly SettableTimeProvider _timeProvider = new(s_now);

	/// <summary>How a load of the Users and Roles fails in a test.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum LoadFailure
	{
		FailedResult,
		ThrownException,
	}

	[Theory]
	[InlineData(0, 1)]
	[InlineData(29.999, 1)]
	[InlineData(30, 2)]
	[InlineData(60, 2)]
	public async Task GetOrLoadAsync_SecondCallAfterElapsedTime_LoadsAgainOnlyOnceCacheTimePassed(
		double elapsedSeconds, int expectedLoads)
	{
		// Arrange
		UsersAndRolesCache cache = new(_timeProvider, NullLogger<UsersAndRolesCache>.Instance);
		CountingLoad load = new(_ => Task.FromResult(Ok("auth0|ada")));
		await cache.GetOrLoadAsync(load.RunAsync, TestContext.Current.CancellationToken);
		_timeProvider.Advance(TimeSpan.FromSeconds(elapsedSeconds));

		// Act
		Result<UsersAndRoles> result = await cache.GetOrLoadAsync(load.RunAsync, TestContext.Current.CancellationToken);

		// Assert
		UsersAndRolesCache.Duration.Should().Be(TimeSpan.FromSeconds(30));
		result.Success.Should().BeTrue();
		result.Value!.Users.Should().ContainSingle().Which.Id.Should().Be("auth0|ada");
		load.Count.Should().Be(expectedLoads);
	}

	[Theory]
	[InlineData(LoadFailure.FailedResult)]
	[InlineData(LoadFailure.ThrownException)]
	public async Task GetOrLoadAsync_LoadFails_NextCallLoadsAgain(LoadFailure failure)
	{
		// Arrange
		UsersAndRolesCache cache = new(_timeProvider, NullLogger<UsersAndRolesCache>.Instance);
		InvalidOperationException thrown = new("the load failed");
		CountingLoad load = new(_ => Task.FromResult(Ok("auth0|ada")));
		CountingLoad failingLoad = new(_ => failure switch
		{
			LoadFailure.FailedResult =>
				Task.FromResult(Result.Fail<UsersAndRoles>(ManagementApiErrors.Unavailable, "Auth0 is unavailable.")),
			LoadFailure.ThrownException => Task.FromException<Result<UsersAndRoles>>(thrown),
			_ => throw new ArgumentOutOfRangeException(nameof(failure), failure, null),
		});

		// Act
		Func<Task<Result<UsersAndRoles>>> first = () =>
			cache.GetOrLoadAsync(failingLoad.RunAsync, TestContext.Current.CancellationToken);
		if (failure == LoadFailure.ThrownException)
		{
			(await first.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(thrown);
		}
		else
		{
			Result<UsersAndRoles> failed = await first();
			failed.Error.Should().Be(new ResultError(ManagementApiErrors.Unavailable, "Auth0 is unavailable."));
		}

		Result<UsersAndRoles> next = await cache.GetOrLoadAsync(load.RunAsync, TestContext.Current.CancellationToken);

		// Assert
		next.Success.Should().BeTrue();
		failingLoad.Count.Should().Be(1);
		load.Count.Should().Be(1);
	}

	// The age comes from elapsed time, so moving the wall clock neither keeps the list too long nor drops it early.
	[Theory]
	[InlineData(-3600, 30, 2)]
	[InlineData(3600, 0, 1)]
	public async Task GetOrLoadAsync_WallClockMoved_LoadsAgainOnlyOnceCacheTimeElapsed(double wallClockShiftSeconds,
		double elapsedSeconds, int expectedLoads)
	{
		// Arrange
		UsersAndRolesCache cache = new(_timeProvider, NullLogger<UsersAndRolesCache>.Instance);
		CountingLoad load = new(_ => Task.FromResult(Ok("auth0|ada")));
		await cache.GetOrLoadAsync(load.RunAsync, TestContext.Current.CancellationToken);
		_timeProvider.Advance(TimeSpan.FromSeconds(elapsedSeconds));
		_timeProvider.Now += TimeSpan.FromSeconds(wallClockShiftSeconds);

		// Act
		Result<UsersAndRoles> result = await cache.GetOrLoadAsync(load.RunAsync, TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		load.Count.Should().Be(expectedLoads);
	}

	[Fact]
	public async Task GetOrLoadAsync_LoadThrows_LogsExceptionAndRethrowsToWaitingCaller()
	{
		// Arrange
		CapturingLogger logger = new();
		UsersAndRolesCache cache = new(_timeProvider, logger);
		InvalidOperationException thrown = new("the load failed");
		CountingLoad load = new(_ => Task.FromException<Result<UsersAndRoles>>(thrown));

		// Act
		Func<Task<Result<UsersAndRoles>>> call = () =>
			cache.GetOrLoadAsync(load.RunAsync, TestContext.Current.CancellationToken);

		// Assert
		(await call.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(thrown);
		logger.Entries.Should().ContainSingle()
			.Which.Should().Be((LogLevel.Error, (Exception?)thrown,
				(string?)"Loading the Users and Roles for the Users page failed"));
	}

	[Fact]
	public async Task GetOrLoadAsync_ConcurrentMisses_LoadsOnce()
	{
		// Arrange
		UsersAndRolesCache cache = new(_timeProvider, NullLogger<UsersAndRolesCache>.Instance);
		TaskCompletionSource<Result<UsersAndRoles>> gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
		CountingLoad load = new(_ => gate.Task);
		Result<UsersAndRoles> loaded = Ok("auth0|ada");

		// Act
		Task<Result<UsersAndRoles>>[] callers =
		[
			.. Enumerable.Range(0, 3)
				.Select(_ => cache.GetOrLoadAsync(load.RunAsync, TestContext.Current.CancellationToken)),
		];
		callers.Should().OnlyContain(caller => !caller.IsCompleted, "every caller waits on the one load");
		gate.SetResult(loaded);
		Result<UsersAndRoles>[] results = await Task.WhenAll(callers);

		// Assert
		load.Count.Should().Be(1);
		results.Should().OnlyContain(result => ReferenceEquals(result, loaded));
	}

	[Fact]
	public async Task GetOrLoadAsync_OneWaitingCallerCancels_OtherCallerStillGetsResult()
	{
		// Arrange
		UsersAndRolesCache cache = new(_timeProvider, NullLogger<UsersAndRolesCache>.Instance);
		TaskCompletionSource<Result<UsersAndRoles>> gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
		CountingLoad load = new(_ => gate.Task);
		Result<UsersAndRoles> loaded = Ok("auth0|ada");
		using CancellationTokenSource cancelling =
			CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
		Task<Result<UsersAndRoles>> cancelled = cache.GetOrLoadAsync(load.RunAsync, cancelling.Token);
		Task<Result<UsersAndRoles>> waiting =
			cache.GetOrLoadAsync(load.RunAsync, TestContext.Current.CancellationToken);

		// Act
		await cancelling.CancelAsync();
		Func<Task> cancelledWait = () => cancelled;
		await cancelledWait.Should().ThrowAsync<OperationCanceledException>();
		gate.SetResult(loaded);
		Result<UsersAndRoles> result = await waiting;

		// Assert
		result.Should().BeSameAs(loaded);
		load.Count.Should().Be(1);
	}

	[Fact]
	public async Task Clear_AfterResultCached_NextCallLoadsAgain()
	{
		// Arrange
		UsersAndRolesCache cache = new(_timeProvider, NullLogger<UsersAndRolesCache>.Instance);
		CountingLoad load = new(_ => Task.FromResult(Ok("auth0|ada")));
		await cache.GetOrLoadAsync(load.RunAsync, TestContext.Current.CancellationToken);

		// Act
		cache.Clear();
		await cache.GetOrLoadAsync(load.RunAsync, TestContext.Current.CancellationToken);

		// Assert
		load.Count.Should().Be(2);
	}

	// The load started before Clear() finishes last, so if it were kept it would replace the newer result.
	[Fact]
	public async Task Clear_WhileLoadRuns_NextCallLoadsAgain()
	{
		// Arrange
		UsersAndRolesCache cache = new(_timeProvider, NullLogger<UsersAndRolesCache>.Instance);
		TaskCompletionSource<Result<UsersAndRoles>> gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
		Result<UsersAndRoles> before = Ok("auth0|before");
		Result<UsersAndRoles> after = Ok("auth0|after");
		CountingLoad load = new(count => count == 1 ? gate.Task : Task.FromResult(after));
		Task<Result<UsersAndRoles>> running = cache.GetOrLoadAsync(load.RunAsync, TestContext.Current.CancellationToken);

		// Act
		cache.Clear();
		Result<UsersAndRoles> next = await cache.GetOrLoadAsync(load.RunAsync, TestContext.Current.CancellationToken);
		gate.SetResult(before);
		Result<UsersAndRoles> runningResult = await running;
		Result<UsersAndRoles> kept = await cache.GetOrLoadAsync(load.RunAsync, TestContext.Current.CancellationToken);

		// Assert
		runningResult.Should().BeSameAs(before, "a caller waiting on the old load still gets its result");
		next.Should().BeSameAs(after);
		kept.Should().BeSameAs(after, "the load started before Clear() isn't kept");
		load.Count.Should().Be(2);
	}

	private static Result<UsersAndRoles> Ok(string userId)
	{
		return Result.Ok(new UsersAndRoles([new UserWithRoles(userId, null, null, [])], []));
	}

	// Counts the loads the cache starts; the delegate gets the 1-based number of this load.
	private sealed class CountingLoad(Func<int, Task<Result<UsersAndRoles>>> load)
	{
		private int _count;

		public int Count => Volatile.Read(ref _count);

		public Task<Result<UsersAndRoles>> RunAsync(CancellationToken cancellationToken)
		{
			return load(Interlocked.Increment(ref _count));
		}
	}

	// Keeps each entry's level, exception and message template (the state's {OriginalFormat} value, null when the state
	// carries none), so a test can check what was logged and that it was logged through a template.
	private sealed class CapturingLogger : ILogger<UsersAndRolesCache>
	{
		public ConcurrentQueue<(LogLevel Level, Exception? Exception, string? Template)> Entries { get; } = new();

		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
			Func<TState, Exception?, string> formatter)
		{
			string? template = state is IReadOnlyList<KeyValuePair<string, object?>> values
				? values.FirstOrDefault(value => value.Key == "{OriginalFormat}").Value as string
				: null;
			Entries.Enqueue((logLevel, exception, template));
		}
	}
}

/// <summary>
///   A clock a test sets by hand: <see cref="Advance" /> moves both the wall clock and the timestamp, and setting
///   <see cref="Now" /> moves only the wall clock.
/// </summary>
internal sealed class SettableTimeProvider(DateTimeOffset now) : TimeProvider
{
	private long _timestamp;

	public DateTimeOffset Now { get; set; } = now;

	public override long TimestampFrequency => TimeSpan.TicksPerSecond;

	public override DateTimeOffset GetUtcNow() => Now;

	public override long GetTimestamp() => Interlocked.Read(ref _timestamp);

	public void Advance(TimeSpan elapsed)
	{
		Now += elapsed;
		Interlocked.Add(ref _timestamp, elapsed.Ticks);
	}
}
