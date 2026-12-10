// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersAndRolesCacheTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using System.Diagnostics.CodeAnalysis;

using Domain.Abstractions;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using UI.Components.Features.Users;
using UI.InMemory;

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
	public async Task GetAsync_SecondCallAfterElapsedTime_LoadsAgainOnlyOnceCacheTimePassed(
		double elapsedSeconds, int expectedLoads)
	{
		// Arrange
		CountingTenant tenant = new(_ => Users("auth0|ada"));
		UsersAndRolesCache cache = CreateCache(tenant);
		await cache.GetAsync(TestContext.Current.CancellationToken);
		_timeProvider.Advance(TimeSpan.FromSeconds(elapsedSeconds));

		// Act
		Result<UsersAndRoles> result = await cache.GetAsync(TestContext.Current.CancellationToken);

		// Assert
		UsersAndRolesCache.Duration.Should().Be(TimeSpan.FromSeconds(30));
		result.Success.Should().BeTrue();
		result.Value!.Users.Should().ContainSingle().Which.Id.Should().Be("auth0|ada");
		tenant.Loads.Should().Be(expectedLoads);
	}

	[Theory]
	[InlineData(LoadFailure.FailedResult)]
	[InlineData(LoadFailure.ThrownException)]
	public async Task GetAsync_LoadFails_NextCallLoadsAgain(LoadFailure failure)
	{
		// Arrange
		InvalidOperationException thrown = new("the load failed");
		CountingTenant tenant = new(count => (count, failure) switch
		{
			( > 1, _) => Users("auth0|ada"),
			(_, LoadFailure.FailedResult) => Task.FromResult(
				Result.Fail<IReadOnlyList<UserSummary>>(ManagementApiErrors.Unavailable, "Auth0 is unavailable.")),
			(_, LoadFailure.ThrownException) => Task.FromException<Result<IReadOnlyList<UserSummary>>>(thrown),
			_ => throw new ArgumentOutOfRangeException(nameof(failure), failure, null),
		});
		UsersAndRolesCache cache = CreateCache(tenant);

		// Act
		Func<Task<Result<UsersAndRoles>>> first = () => cache.GetAsync(TestContext.Current.CancellationToken);
		if (failure == LoadFailure.ThrownException)
		{
			(await first.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(thrown);
		}
		else
		{
			Result<UsersAndRoles> failed = await first();
			failed.Error.Should().Be(new ResultError(ManagementApiErrors.Unavailable, "Auth0 is unavailable."));
		}

		Result<UsersAndRoles> next = await cache.GetAsync(TestContext.Current.CancellationToken);

		// Assert
		next.Success.Should().BeTrue();
		tenant.Loads.Should().Be(2);
	}

	// The age comes from elapsed time, so moving the wall clock neither keeps the list too long nor drops it early.
	[Theory]
	[InlineData(-3600, 30, 2)]
	[InlineData(3600, 0, 1)]
	public async Task GetAsync_WallClockMoved_LoadsAgainOnlyOnceCacheTimeElapsed(double wallClockShiftSeconds,
		double elapsedSeconds, int expectedLoads)
	{
		// Arrange
		CountingTenant tenant = new(_ => Users("auth0|ada"));
		UsersAndRolesCache cache = CreateCache(tenant);
		await cache.GetAsync(TestContext.Current.CancellationToken);
		_timeProvider.Advance(TimeSpan.FromSeconds(elapsedSeconds));
		_timeProvider.Now += TimeSpan.FromSeconds(wallClockShiftSeconds);

		// Act
		Result<UsersAndRoles> result = await cache.GetAsync(TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		tenant.Loads.Should().Be(expectedLoads);
	}

	[Fact]
	public async Task GetAsync_LoadThrows_LogsExceptionAndRethrowsToWaitingCaller()
	{
		// Arrange
		CapturingLogger<UsersAndRolesCache> logger = new();
		InvalidOperationException thrown = new("the load failed");
		CountingTenant tenant = new(_ => Task.FromException<Result<IReadOnlyList<UserSummary>>>(thrown));
		UsersAndRolesCache cache = new(tenant.Api, _timeProvider, logger);

		// Act
		Func<Task<Result<UsersAndRoles>>> call = () => cache.GetAsync(TestContext.Current.CancellationToken);

		// Assert
		(await call.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(thrown);
		LogEntry entry = logger.Entries.Should().ContainSingle().Subject;
		entry.Level.Should().Be(LogLevel.Error);
		entry.Exception.Should().BeSameAs(thrown);
		entry.Template.Should().Be("Loading the Users and Roles for the Users page failed");
	}

	[Fact]
	public async Task GetAsync_ConcurrentMisses_LoadsOnce()
	{
		// Arrange
		TaskCompletionSource<Result<IReadOnlyList<UserSummary>>> gate =
			new(TaskCreationOptions.RunContinuationsAsynchronously);
		CountingTenant tenant = new(_ => gate.Task);
		UsersAndRolesCache cache = CreateCache(tenant);

		// Act
		Task<Result<UsersAndRoles>>[] callers =
		[
			.. Enumerable.Range(0, 3).Select(_ => cache.GetAsync(TestContext.Current.CancellationToken)),
		];
		callers.Should().OnlyContain(caller => !caller.IsCompleted, "every caller waits on the one load");
		gate.SetResult(await Users("auth0|ada"));
		Result<UsersAndRoles>[] results = await Task.WhenAll(callers);

		// Assert
		tenant.Loads.Should().Be(1);
		results.Should().OnlyContain(result => ReferenceEquals(result, results[0]));
		results[0].Value!.Users.Should().ContainSingle().Which.Id.Should().Be("auth0|ada");
	}

	[Fact]
	public async Task GetAsync_OneWaitingCallerCancels_OtherCallerStillGetsResult()
	{
		// Arrange
		TaskCompletionSource<Result<IReadOnlyList<UserSummary>>> gate =
			new(TaskCreationOptions.RunContinuationsAsynchronously);
		CountingTenant tenant = new(_ => gate.Task);
		UsersAndRolesCache cache = CreateCache(tenant);
		using CancellationTokenSource cancelling =
			CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
		Task<Result<UsersAndRoles>> cancelled = cache.GetAsync(cancelling.Token);
		Task<Result<UsersAndRoles>> waiting = cache.GetAsync(TestContext.Current.CancellationToken);

		// Act
		await cancelling.CancelAsync();
		Func<Task> cancelledWait = () => cancelled;
		await cancelledWait.Should().ThrowAsync<OperationCanceledException>();
		gate.SetResult(await Users("auth0|ada"));
		Result<UsersAndRoles> result = await waiting;

		// Assert
		result.Value!.Users.Should().ContainSingle().Which.Id.Should().Be("auth0|ada");
		tenant.Loads.Should().Be(1);
	}

	[Fact]
	public async Task RoleChanged_AfterResultCached_NextCallLoadsAgain()
	{
		// Arrange
		CountingTenant tenant = new(_ => Users("auth0|ada"));
		UsersAndRolesCache cache = CreateCache(tenant);
		await cache.GetAsync(TestContext.Current.CancellationToken);

		// Act
		cache.RoleChanged();
		await cache.GetAsync(TestContext.Current.CancellationToken);

		// Assert
		tenant.Loads.Should().Be(2);
	}

	// The load started before RoleChanged() finishes last, so if it were kept it would replace the newer result.
	[Fact]
	public async Task RoleChanged_WhileLoadRuns_NextCallLoadsAgain()
	{
		// Arrange
		TaskCompletionSource<Result<IReadOnlyList<UserSummary>>> gate =
			new(TaskCreationOptions.RunContinuationsAsynchronously);
		CountingTenant tenant = new(count => count == 1 ? gate.Task : Users("auth0|after"));
		UsersAndRolesCache cache = CreateCache(tenant);
		Task<Result<UsersAndRoles>> running = cache.GetAsync(TestContext.Current.CancellationToken);

		// Act
		cache.RoleChanged();
		Result<UsersAndRoles> next = await cache.GetAsync(TestContext.Current.CancellationToken);
		gate.SetResult(await Users("auth0|before"));
		Result<UsersAndRoles> runningResult = await running;
		Result<UsersAndRoles> kept = await cache.GetAsync(TestContext.Current.CancellationToken);

		// Assert
		runningResult.Value!.Users.Should().ContainSingle().Which.Id
			.Should().Be("auth0|before", "a caller waiting on the old load still gets its result");
		next.Value!.Users.Should().ContainSingle().Which.Id.Should().Be("auth0|after");
		kept.Value!.Users.Should().ContainSingle().Which.Id
			.Should().Be("auth0|after", "the load started before RoleChanged() isn't kept");
		tenant.Loads.Should().Be(2);
	}

	// What a Role change is for: the Users page shows the Tenant as the change left it, not the list kept before it.
	[Theory]
	[InlineData(true, "Admin")]
	[InlineData(false, null)]
	public async Task GetAsync_RoleAssignedInTenant_ShowsItOnlyAfterRoleChanged(bool roleChanged,
		string? expectedRole)
	{
		// Arrange
		InMemoryTenant tenant = new();
		tenant.AddUser(new UserSummary("auth0|ada", "Ada Lovelace", "ada@example.com"))
			.AddRole(new RoleSummary("rol_admin", "Admin"));
		UsersAndRolesCache cache = new(tenant, _timeProvider, NullLogger<UsersAndRolesCache>.Instance);
		await cache.GetAsync(TestContext.Current.CancellationToken);
		tenant.AddMember("rol_admin", "auth0|ada");

		// Act
		if (roleChanged)
		{
			cache.RoleChanged();
		}

		Result<UsersAndRoles> result = await cache.GetAsync(TestContext.Current.CancellationToken);

		// Assert
		string[] expectedRoles = expectedRole is null ? [] : [expectedRole];
		result.Value!.Users.Should().ContainSingle().Which.Roles.Should().Equal(expectedRoles);
	}

	private UsersAndRolesCache CreateCache(CountingTenant tenant)
	{
		return new UsersAndRolesCache(tenant.Api, _timeProvider, NullLogger<UsersAndRolesCache>.Instance);
	}

	private static Task<Result<IReadOnlyList<UserSummary>>> Users(string userId)
	{
		return Task.FromResult(Result.Ok<IReadOnlyList<UserSummary>>([new UserSummary(userId, null, null)]));
	}

	// A Management API with no Roles that counts the loads the cache starts by its Users lists; the delegate gets the
	// 1-based number of this load.
	private sealed class CountingTenant
	{
		private int _loads;

		public CountingTenant(Func<int, Task<Result<IReadOnlyList<UserSummary>>>> listUsers)
		{
			Api.ListUsersAsync(Arg.Any<CancellationToken>())
				.Returns(_ => listUsers(Interlocked.Increment(ref _loads)));
			Api.ListRolesAsync(Arg.Any<CancellationToken>())
				.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([]));
		}

		public IManagementApi Api { get; } = Substitute.For<IManagementApi>();

		public int Loads => Volatile.Read(ref _loads);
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
