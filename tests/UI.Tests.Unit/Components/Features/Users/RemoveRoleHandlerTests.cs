// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     RemoveRoleHandlerTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Unit
// =============================================

using System.Collections.Concurrent;
using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using UI.Components.Features.Users;

using TestContext = Xunit.TestContext;

namespace UI.Tests.Unit.Components.Features.Users;

public class RemoveRoleHandlerTests
{
	private const string AdminId = "auth0|admin";
	private const string AdminRoleId = "rol_admin";
	private const string ViewerRoleId = "rol_viewer";
	private const string BoundaryMessage = "a failure message from the boundary";

	private readonly AdminRemovals _adminRemovals = new(new SettableTimeProvider(DateTimeOffset.UnixEpoch));
	private readonly CapturingLogger _logger = new();
	private readonly IManagementApi _managementApi = Substitute.For<IManagementApi>();

	public RemoveRoleHandlerTests()
	{
		_managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>(
			[
				new RoleSummary(AdminRoleId, ApplicationConstants.AdminRole),
				new RoleSummary(ViewerRoleId, "Viewer"),
			]));
		_managementApi.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Ok());

		// The caller still holds the Admin Role in the Tenant unless a test says otherwise.
		_managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>(
			[
				new RoleSummary(AdminRoleId, ApplicationConstants.AdminRole),
				new RoleSummary(ViewerRoleId, "Viewer"),
			]));

		// The caller and Ada hold the Admin Role in the Tenant unless a test says otherwise.
		_managementApi.ListRoleMembersAsync(AdminRoleId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>(
			[
				new UserSummary(AdminId, "Ada Admin", "admin@example.com"),
				new UserSummary("auth0|ada", "Ada Lovelace", "ada@example.com"),
			]));
	}

	public static TheoryData<string, string> Removals => new()
	{
		{ "auth0|ada", AdminRoleId },
		{ AdminId, ViewerRoleId },
	};

	public static TheoryData<string, string> BoundaryFailures
	{
		get
		{
			TheoryData<string, string> data = [];
			foreach (string code in new[]
				{
					ManagementApiErrors.UserNotFound, ManagementApiErrors.RoleNotFound, ManagementApiErrors.RateLimited,
					ManagementApiErrors.Forbidden, ManagementApiErrors.Unavailable,
				})
			{
				data.Add("roles", code);
				data.Add("remove", code);
			}

			return data;
		}
	}

	public static TheoryData<string> LastAdminMemberLists => ["only the target", "empty"];

	// A blank member id with the target User in the list, or alone.
	public static TheoryData<string, bool> BlankIdMemberLists => new()
	{
		{ null!, true },
		{ "", true },
		{ " ", true },
		{ "\t", true },
		{ " ", false },
	};

	public static TheoryData<string> NonAdminRemovalTargets => ["auth0|ada", AdminId];

	public static TheoryData<string, string> AdminGuardLookupFailures
	{
		get
		{
			TheoryData<string, string> data = [];
			foreach (string code in new[]
				{
					ManagementApiErrors.RoleNotFound, ManagementApiErrors.RateLimited, ManagementApiErrors.Forbidden,
					ManagementApiErrors.Unavailable,
				})
			{
				data.Add("roles", code);
				data.Add("members", code);
			}

			return data;
		}
	}

	public static TheoryData<string> CallerChecksNotForbidden =>
	[
		"still an Admin", "signed in without the Admin Role", "Admin Role removed", ManagementApiErrors.UserNotFound,
		ManagementApiErrors.RateLimited, ManagementApiErrors.Unavailable,
	];

	public static TheoryData<string> NotAdminCallers =>
		["signed out", "signed in without the Admin Role", "Admin without a NameIdentifier"];

	public static TheoryData<string> AdminLossesInTenant =>
	[
		"Admin Role removed", ManagementApiErrors.UserNotFound, ManagementApiErrors.Forbidden,
	];

	public static TheoryData<string> NoAdminRemovals =>
	[
		"still an Admin", ManagementApiErrors.RateLimited, ManagementApiErrors.Unavailable,
		"signed in without the Admin Role",
	];

	[Theory]
	[MemberData(nameof(Removals))]
	public async Task HandleAsync_RemovalOtherThanOwnAdminRole_RemovesThroughManagementApiAndSucceeds(string userId,
		string roleId)
	{
		// Arrange
		RemoveRoleCommand command = new(userId, roleId);

		// Act
		Result result = await CreateHandler().HandleAsync(command, Callers.Admin(AdminId),
			TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		await _managementApi.Received(1)
			.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
		await _managementApi.Received(1).RemoveRoleAsync(userId, roleId, Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task HandleAsync_OwnAdminRole_FailsWithOwnAdminRemovalWithoutRemoving()
	{
		// Arrange
		RemoveRoleCommand command = new(AdminId, AdminRoleId);

		// Act
		Result result = await CreateHandler().HandleAsync(command, Callers.Admin(AdminId),
			TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(
			new ResultError(RoleChangeErrors.OwnAdminRemoval, RoleChangeErrors.OwnAdminRemovalMessage));
		result.Error!.Message.Should().Be("You can't remove your own Admin Role.");
		await _managementApi.DidNotReceive()
			.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	[Theory]
	[MemberData(nameof(LastAdminMemberLists))]
	public async Task HandleAsync_NoOtherAdminRoleMember_FailsWithLastAdminRemovalWithoutRemoving(string members)
	{
		// Arrange
		IReadOnlyList<UserSummary> memberList = members == "only the target"
			? [new UserSummary("auth0|ada", "Ada Lovelace", "ada@example.com")]
			: [];
		_managementApi.ListRoleMembersAsync(AdminRoleId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok(memberList));

		// Act
		Result result = await CreateHandler().HandleAsync(new RemoveRoleCommand("auth0|ada", AdminRoleId),
			Callers.Admin(AdminId), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(
			new ResultError(RoleChangeErrors.LastAdminRemoval, RoleChangeErrors.LastAdminRemovalMessage));
		result.Error!.Code.Should().Be("Role.LastAdminRemoval");
		result.Error.Message.Should()
			.Be("You can't remove the Admin Role from the last User who holds it, so the Tenant keeps an Admin.");
		await _managementApi.DidNotReceive()
			.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task HandleAsync_AdminRoleWithAnotherMember_ChecksMembersThenRemoves()
	{
		// Arrange
		RemoveRoleCommand command = new("auth0|ada", AdminRoleId);

		// Act
		Result result = await CreateHandler().HandleAsync(command, Callers.Admin(AdminId),
			TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		await _managementApi.Received(1)
			.ListRoleMembersAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
		Received.InOrder(() =>
		{
			_managementApi.ListRoleMembersAsync(AdminRoleId, Arg.Any<CancellationToken>());
			_managementApi.RemoveRoleAsync("auth0|ada", AdminRoleId, Arg.Any<CancellationToken>());
		});
		await _managementApi.Received(1)
			.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	[Theory]
	[MemberData(nameof(BlankIdMemberLists))]
	public async Task HandleAsync_OtherAdminRoleMembersHaveBlankIds_FailsWithLastAdminRemovalWithoutRemoving(
		string blankId, bool withTarget)
	{
		// Arrange
		UserSummary blank = new(blankId, "No Id", "no-id@example.com");
		IReadOnlyList<UserSummary> memberList = withTarget
			? [new UserSummary("auth0|ada", "Ada Lovelace", "ada@example.com"), blank]
			: [blank];
		_managementApi.ListRoleMembersAsync(AdminRoleId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok(memberList));

		// Act
		Result result = await CreateHandler().HandleAsync(new RemoveRoleCommand("auth0|ada", AdminRoleId),
			Callers.Admin(AdminId), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(
			new ResultError(RoleChangeErrors.LastAdminRemoval, RoleChangeErrors.LastAdminRemovalMessage));
		await _managementApi.DidNotReceive()
			.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task HandleAsync_BlankIdMemberAndAnotherAdminRoleMember_Removes()
	{
		// Arrange
		_managementApi.ListRoleMembersAsync(AdminRoleId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>(
			[
				new UserSummary("auth0|ada", "Ada Lovelace", "ada@example.com"),
				new UserSummary(" ", "No Id", "no-id@example.com"),
				new UserSummary(AdminId, "Ada Admin", "admin@example.com"),
			]));

		// Act
		Result result = await CreateHandler().HandleAsync(new RemoveRoleCommand("auth0|ada", AdminRoleId),
			Callers.Admin(AdminId), TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		await _managementApi.Received(1)
			.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
		await _managementApi.Received(1).RemoveRoleAsync("auth0|ada", AdminRoleId, Arg.Any<CancellationToken>());
	}

	[Theory]
	[MemberData(nameof(NonAdminRemovalTargets))]
	public async Task HandleAsync_NonAdminRole_RemovesWithoutListingRoleMembers(string userId)
	{
		// Arrange
		RemoveRoleCommand command = new(userId, ViewerRoleId);

		// Act
		Result result = await CreateHandler().HandleAsync(command, Callers.Admin(AdminId),
			TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		await _managementApi.DidNotReceive()
			.ListRoleMembersAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
		await _managementApi.Received(1).RemoveRoleAsync(userId, ViewerRoleId, Arg.Any<CancellationToken>());
	}

	[Theory]
	[MemberData(nameof(AdminGuardLookupFailures))]
	public async Task HandleAsync_AdminGuardLookupFails_ReturnsThatFailureWithoutRemoving(string failingCall,
		string code)
	{
		// Arrange
		if (failingCall == "roles")
		{
			_managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
				.Returns(Result.Fail<IReadOnlyList<RoleSummary>>(code, BoundaryMessage));
		}
		else
		{
			_managementApi.ListRoleMembersAsync(AdminRoleId, Arg.Any<CancellationToken>())
				.Returns(Result.Fail<IReadOnlyList<UserSummary>>(code, BoundaryMessage));
		}

		// Act
		Result result = await CreateHandler().HandleAsync(new RemoveRoleCommand("auth0|ada", AdminRoleId),
			Callers.Admin(AdminId), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(code, BoundaryMessage));
		await _managementApi.DidNotReceive()
			.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	[Theory]
	[MemberData(nameof(BoundaryFailures))]
	public async Task HandleAsync_ManagementApiFails_ReturnsThatFailure(string failingCall, string code)
	{
		// Arrange
		if (failingCall == "roles")
		{
			_managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
				.Returns(Result.Fail<IReadOnlyList<RoleSummary>>(code, BoundaryMessage));
		}
		else
		{
			_managementApi.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
				.Returns(Result.Fail(code, BoundaryMessage));
		}

		// The Role lookup (ListRolesAsync) runs on every removal, since the command carries only the Role's id; this
		// self-removal of a Role that isn't Admin reaches RemoveRoleAsync because the lookup finds the Role isn't Admin.
		RemoveRoleCommand command = new(AdminId, ViewerRoleId);

		// Act
		Result result = await CreateHandler().HandleAsync(command, Callers.Admin(AdminId),
			TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(code, BoundaryMessage));
		if (failingCall == "roles")
		{
			await _managementApi.DidNotReceive()
				.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
		}
	}

	[Theory]
	[InlineData("", ViewerRoleId, "User.IdRequired")]
	[InlineData("auth0|ada", " ", "Role.IdRequired")]
	public async Task HandleAsync_InvalidCommand_FailsWithValidationCodeWithoutCallingManagementApi(string userId,
		string roleId, string expectedCode)
	{
		// Arrange
		RemoveRoleCommand command = new(userId, roleId);

		// Act
		Result result = await CreateHandler().HandleAsync(command, Callers.Admin(AdminId),
			TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error!.Code.Should().Be(expectedCode);
		_managementApi.ReceivedCalls().Should().BeEmpty();
	}

	[Theory]
	[MemberData(nameof(NotAdminCallers))]
	public async Task HandleAsync_CallerNotAdmin_FailsWithAdminRequiredWithoutCallingManagementApi(string caller)
	{
		// Arrange
		ClaimsPrincipal principal = Callers.NotAdmin(caller, AdminId);

		// Act
		Result result = await CreateHandler().HandleAsync(new RemoveRoleCommand(AdminId, AdminRoleId), principal,
			TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage));
		_managementApi.ReceivedCalls().Should().BeEmpty();
	}

	[Fact]
	public async Task HandleAsync_CallerNoLongerAdminInTenant_FailsWithAdminRequiredWithoutRemoving()
	{
		// Arrange
		// The circuit's claim still says Admin, but the Tenant has since removed the Role.
		_managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([new RoleSummary(ViewerRoleId, "Viewer")]));

		// Act
		Result result = await CreateHandler().HandleAsync(new RemoveRoleCommand("auth0|ada", AdminRoleId),
			Callers.Admin(AdminId), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage));
		await _managementApi.Received(1).ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>());
		await _managementApi.DidNotReceive()
			.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task HandleAsync_CallerNotFoundInTenant_FailsWithAdminRequiredWithoutRemoving()
	{
		// Arrange
		// The circuit's claim still says Admin, but the Tenant no longer has the caller.
		_managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
			.Returns(Result.Fail<IReadOnlyList<RoleSummary>>(ManagementApiErrors.UserNotFound, BoundaryMessage));

		// Act
		Result result = await CreateHandler().HandleAsync(new RemoveRoleCommand("auth0|ada", AdminRoleId),
			Callers.Admin(AdminId), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage));
		await _managementApi.DidNotReceive()
			.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	[Theory]
	[MemberData(nameof(AdminLossesInTenant))]
	public async Task HandleAsync_TenantNoLongerHasCallerAsAdmin_RemembersAdminRemoval(string loss)
	{
		// Arrange
		_managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
			.Returns(loss is ManagementApiErrors.UserNotFound or ManagementApiErrors.Forbidden
				? Result.Fail<IReadOnlyList<RoleSummary>>(loss, BoundaryMessage)
				: Result.Ok<IReadOnlyList<RoleSummary>>([new RoleSummary(ViewerRoleId, "Viewer")]));

		// Act
		await CreateHandler().HandleAsync(new RemoveRoleCommand("auth0|ada", ViewerRoleId), Callers.Admin(AdminId),
			TestContext.Current.CancellationToken);

		// Assert
		_adminRemovals.Contains(AdminId).Should().BeTrue();
	}

	[Theory]
	[MemberData(nameof(NoAdminRemovals))]
	public async Task HandleAsync_NoAdminRemovalFound_RemembersNoRemoval(string scenario)
	{
		// Arrange
		ClaimsPrincipal principal = scenario == "signed in without the Admin Role"
			? Callers.NotAdmin(scenario, AdminId)
			: Callers.Admin(AdminId);
		if (scenario is not ("still an Admin" or "signed in without the Admin Role"))
		{
			_managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
				.Returns(Result.Fail<IReadOnlyList<RoleSummary>>(scenario, BoundaryMessage));
		}

		// Act
		Result result = await CreateHandler().HandleAsync(new RemoveRoleCommand("auth0|ada", ViewerRoleId), principal,
			TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().Be(scenario == "still an Admin");
		_adminRemovals.Contains(AdminId).Should().BeFalse();
	}

	[Theory]
	[InlineData(ManagementApiErrors.RateLimited)]
	[InlineData(ManagementApiErrors.Forbidden)]
	[InlineData(ManagementApiErrors.Unavailable)]
	public async Task HandleAsync_CallerRoleLookupFails_ReturnsThatFailureWithoutRemoving(string code)
	{
		// Arrange
		_managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
			.Returns(Result.Fail<IReadOnlyList<RoleSummary>>(code, BoundaryMessage));

		// Act
		Result result = await CreateHandler().HandleAsync(new RemoveRoleCommand("auth0|ada", AdminRoleId),
			Callers.Admin(AdminId), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(code, BoundaryMessage));
		await _managementApi.DidNotReceive()
			.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	// A failed or interrupted call may still have been applied in the Tenant, so the cache is cleared either way.
	[Theory]
	[InlineData(RoleCallOutcome.Success)]
	[InlineData(RoleCallOutcome.FailedResult)]
	[InlineData(RoleCallOutcome.ThrownCancellation)]
	public async Task HandleAsync_RemoveCallMade_ClearsUsersCache(RoleCallOutcome outcome)
	{
		// Arrange
		UserSummary ada = new("auth0|ada", "Ada Lovelace", "ada@example.com");
		_managementApi.ListUsersAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>([ada]));
		_managementApi.ListRoleMembersAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>([ada]));
		_managementApi.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(outcome switch
			{
				RoleCallOutcome.Success => Task.FromResult(Result.Ok()),
				RoleCallOutcome.FailedResult =>
					Task.FromResult(Result.Fail(ManagementApiErrors.Unavailable, BoundaryMessage)),
				RoleCallOutcome.ThrownCancellation => Task.FromException<Result>(new OperationCanceledException()),
				_ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null),
			});
		UsersAndRolesCache usersCache = new(new SettableTimeProvider(DateTimeOffset.UnixEpoch),
			NullLogger<UsersAndRolesCache>.Instance);
		GetUsersHandler getUsers = new(_managementApi, usersCache);
		await getUsers.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);

		// Act
		Result? result = null;
		OperationCanceledException? cancelled = null;
		try
		{
			result = await CreateHandler(usersCache).HandleAsync(new RemoveRoleCommand("auth0|ada", ViewerRoleId),
				Callers.Admin(AdminId), TestContext.Current.CancellationToken);
		}
		catch (OperationCanceledException exception)
		{
			cancelled = exception;
		}

		await getUsers.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);

		// Assert
		if (outcome == RoleCallOutcome.ThrownCancellation)
		{
			cancelled.Should().NotBeNull();
		}
		else
		{
			cancelled.Should().BeNull();
			result!.Success.Should().Be(outcome == RoleCallOutcome.Success);
		}

		await _managementApi.Received(1).RemoveRoleAsync("auth0|ada", ViewerRoleId, Arg.Any<CancellationToken>());
		await _managementApi.Received(2).ListUsersAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task HandleAsync_CallerRoleLookupForbidden_LogsErrorWithCodeAndNoUserData()
	{
		// Arrange
		_managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
			.Returns(Result.Fail<IReadOnlyList<RoleSummary>>(ManagementApiErrors.Forbidden, BoundaryMessage));

		// Act
		await CreateHandler().HandleAsync(new RemoveRoleCommand("auth0|ada", "rol_editor"), Callers.Admin(AdminId),
			TestContext.Current.CancellationToken);

		// Assert
		(LogLevel Level, string Message, IReadOnlyDictionary<string, object?> State) entry =
			_logger.Entries.Should().ContainSingle().Subject;
		entry.Level.Should().Be(LogLevel.Error);
		entry.State.Should().ContainKey("ErrorCode").WhoseValue.Should().Be(ManagementApiErrors.Forbidden);
		entry.Message.Should().Contain(ManagementApiErrors.Forbidden);
		entry.Message.Should().NotContain(AdminId);
		entry.Message.Should().NotContainEquivalentOf("Bearer");
		entry.Message.Should().NotContainEquivalentOf("token");
		entry.Message.Should().NotContainEquivalentOf("secret");
	}

	[Theory]
	[MemberData(nameof(CallerChecksNotForbidden))]
	public async Task HandleAsync_CallerCheckNotForbidden_LogsNothing(string scenario)
	{
		// Arrange
		ClaimsPrincipal principal = scenario == "signed in without the Admin Role"
			? Callers.NotAdmin(scenario, AdminId)
			: Callers.Admin(AdminId);
		if (scenario == "Admin Role removed")
		{
			_managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
				.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([new RoleSummary("rol_viewer", "Viewer")]));
		}
		else if (scenario is not ("still an Admin" or "signed in without the Admin Role"))
		{
			_managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
				.Returns(Result.Fail<IReadOnlyList<RoleSummary>>(scenario, BoundaryMessage));
		}

		// Act
		Result result = await CreateHandler().HandleAsync(new RemoveRoleCommand("auth0|ada", "rol_editor"), principal,
			TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().Be(scenario == "still an Admin");
		_logger.Entries.Should().BeEmpty();
	}

	private RemoveRoleHandler CreateHandler()
	{
		return new RemoveRoleHandler(_managementApi, new RemoveRoleCommandValidator(), _adminRemovals, _logger);
	}

	private RemoveRoleHandler CreateHandler(UsersAndRolesCache usersCache)
	{
		return new RemoveRoleHandler(_managementApi, new RemoveRoleCommandValidator(), _adminRemovals, _logger,
			usersCache);
	}

	private sealed class CapturingLogger : ILogger<RemoveRoleHandler>
	{
		public ConcurrentQueue<(LogLevel Level, string Message, IReadOnlyDictionary<string, object?> State)> Entries
		{
			get;
		} = new();

		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
			Func<TState, Exception?, string> formatter)
		{
			Dictionary<string, object?> pairs = state is IEnumerable<KeyValuePair<string, object?>> values
				? values.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)
				: [];
			Entries.Enqueue((logLevel, $"{formatter(state, exception)} {exception}", pairs));
		}
	}
}
