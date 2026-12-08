// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AssignRoleHandlerTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Unit
// =============================================

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using UI.Components.Features.Users;

using TestContext = Xunit.TestContext;

namespace UI.Tests.Unit.Components.Features.Users;

public class AssignRoleHandlerTests
{
	private const string AdminId = "auth0|admin";
	private const string BoundaryMessage = "a failure message from the boundary";

	private readonly AdminRemovals _adminRemovals = new(new SettableTimeProvider(DateTimeOffset.UnixEpoch));
	private readonly CapturingLogger _logger = new();
	private readonly IManagementApi _managementApi = Substitute.For<IManagementApi>();

	public AssignRoleHandlerTests()
	{
		// The caller still holds the Admin Role in the Tenant unless a test says otherwise.
		_managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([new RoleSummary("rol_admin", ApplicationConstants.AdminRole)]));
	}

	public static TheoryData<string> BoundaryFailures =>
	[
		ManagementApiErrors.UserNotFound,
		ManagementApiErrors.RoleNotFound,
		ManagementApiErrors.RateLimited,
		ManagementApiErrors.Forbidden,
		ManagementApiErrors.Unavailable,
	];

	public static TheoryData<string> CallerLookupFailures =>
	[
		ManagementApiErrors.RoleNotFound,
		ManagementApiErrors.RateLimited,
		ManagementApiErrors.Forbidden,
		ManagementApiErrors.Unavailable,
	];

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

	[Fact]
	public async Task HandleAsync_AdminAssignsRole_AssignsThroughManagementApiAndSucceeds()
	{
		// Arrange
		_managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Ok());

		// Act
		Result result = await CreateHandler().HandleAsync(new AssignRoleCommand("auth0|ada", "rol_editor"),
			Callers.Admin(AdminId), TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		await _managementApi.Received(1)
			.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
		await _managementApi.Received(1).AssignRoleAsync("auth0|ada", "rol_editor", Arg.Any<CancellationToken>());
	}

	[Theory]
	[MemberData(nameof(BoundaryFailures))]
	public async Task HandleAsync_ManagementApiFails_ReturnsThatFailure(string code)
	{
		// Arrange
		_managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Fail(code, BoundaryMessage));

		// Act
		Result result = await CreateHandler().HandleAsync(new AssignRoleCommand("auth0|ada", "rol_editor"),
			Callers.Admin(AdminId), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(code, BoundaryMessage));
	}

	[Theory]
	[InlineData("", "rol_editor", "User.IdRequired")]
	[InlineData("auth0|ada", " ", "Role.IdRequired")]
	public async Task HandleAsync_InvalidCommand_FailsWithValidationCodeWithoutCallingManagementApi(string userId,
		string roleId, string expectedCode)
	{
		// Arrange
		AssignRoleCommand command = new(userId, roleId);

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
		Result result = await CreateHandler().HandleAsync(new AssignRoleCommand("auth0|ada", "rol_editor"), principal,
			TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage));
		_managementApi.ReceivedCalls().Should().BeEmpty();
	}

	[Fact]
	public async Task HandleAsync_CallerNoLongerAdminInTenant_FailsWithAdminRequiredWithoutAssigning()
	{
		// Arrange
		// The circuit's claim still says Admin, but the Tenant has since removed the Role.
		_managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([new RoleSummary("rol_viewer", "Viewer")]));

		// Act
		Result result = await CreateHandler().HandleAsync(new AssignRoleCommand(AdminId, "rol_admin"),
			Callers.Admin(AdminId), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage));
		await _managementApi.Received(1).ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>());
		await _managementApi.DidNotReceive()
			.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task HandleAsync_CallerNotFoundInTenant_FailsWithAdminRequiredWithoutAssigning()
	{
		// Arrange
		// The circuit's claim still says Admin, but the Tenant no longer has the caller.
		_managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
			.Returns(Result.Fail<IReadOnlyList<RoleSummary>>(ManagementApiErrors.UserNotFound, BoundaryMessage));

		// Act
		Result result = await CreateHandler().HandleAsync(new AssignRoleCommand("auth0|ada", "rol_editor"),
			Callers.Admin(AdminId), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage));
		await _managementApi.DidNotReceive()
			.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	[Theory]
	[MemberData(nameof(AdminLossesInTenant))]
	public async Task HandleAsync_TenantNoLongerHasCallerAsAdmin_RemembersAdminRemoval(string loss)
	{
		// Arrange
		_managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
			.Returns(loss is ManagementApiErrors.UserNotFound or ManagementApiErrors.Forbidden
				? Result.Fail<IReadOnlyList<RoleSummary>>(loss, BoundaryMessage)
				: Result.Ok<IReadOnlyList<RoleSummary>>([new RoleSummary("rol_viewer", "Viewer")]));

		// Act
		await CreateHandler().HandleAsync(new AssignRoleCommand("auth0|ada", "rol_editor"), Callers.Admin(AdminId),
			TestContext.Current.CancellationToken);

		// Assert
		_adminRemovals.Contains(AdminId).Should().BeTrue();
	}

	[Theory]
	[MemberData(nameof(NoAdminRemovals))]
	public async Task HandleAsync_NoAdminRemovalFound_RemembersNoRemoval(string scenario)
	{
		// Arrange
		_managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Ok());
		ClaimsPrincipal principal = scenario == "signed in without the Admin Role"
			? Callers.NotAdmin(scenario, AdminId)
			: Callers.Admin(AdminId);
		if (scenario is not ("still an Admin" or "signed in without the Admin Role"))
		{
			_managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
				.Returns(Result.Fail<IReadOnlyList<RoleSummary>>(scenario, BoundaryMessage));
		}

		// Act
		Result result = await CreateHandler().HandleAsync(new AssignRoleCommand("auth0|ada", "rol_editor"), principal,
			TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().Be(scenario == "still an Admin");
		_adminRemovals.Contains(AdminId).Should().BeFalse();
	}

	[Theory]
	[MemberData(nameof(CallerLookupFailures))]
	public async Task HandleAsync_CallerRoleLookupFails_ReturnsThatFailureWithoutAssigning(string code)
	{
		// Arrange
		_managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
			.Returns(Result.Fail<IReadOnlyList<RoleSummary>>(code, BoundaryMessage));

		// Act
		Result result = await CreateHandler().HandleAsync(new AssignRoleCommand("auth0|ada", "rol_editor"),
			Callers.Admin(AdminId), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(code, BoundaryMessage));
		await _managementApi.DidNotReceive()
			.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	// A failed or interrupted call may still have been applied in the Tenant, so the cache is cleared either way.
	[Theory]
	[InlineData(RoleCallOutcome.Success)]
	[InlineData(RoleCallOutcome.FailedResult)]
	[InlineData(RoleCallOutcome.ThrownCancellation)]
	public async Task HandleAsync_AssignCallMade_ClearsUsersCache(RoleCallOutcome outcome)
	{
		// Arrange
		UserSummary ada = new("auth0|ada", "Ada Lovelace", "ada@example.com");
		_managementApi.ListUsersAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>([ada]));
		_managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([new RoleSummary("rol_editor", "Editor")]));
		_managementApi.ListRoleMembersAsync("rol_editor", Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>([]));
		_managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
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
			result = await CreateHandler(usersCache).HandleAsync(new AssignRoleCommand("auth0|ada", "rol_editor"),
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

		await _managementApi.Received(1).AssignRoleAsync("auth0|ada", "rol_editor", Arg.Any<CancellationToken>());
		await _managementApi.Received(2).ListUsersAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task HandleAsync_CallerRoleLookupForbidden_LogsErrorWithCodeAndNoUserData()
	{
		// Arrange
		_managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
			.Returns(Result.Fail<IReadOnlyList<RoleSummary>>(ManagementApiErrors.Forbidden, BoundaryMessage));

		// Act
		await CreateHandler().HandleAsync(new AssignRoleCommand("auth0|ada", "rol_editor"), Callers.Admin(AdminId),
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
		_managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Ok());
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
		Result result = await CreateHandler().HandleAsync(new AssignRoleCommand("auth0|ada", "rol_editor"), principal,
			TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().Be(scenario == "still an Admin");
		_logger.Entries.Should().BeEmpty();
	}

	private AssignRoleHandler CreateHandler()
	{
		return new AssignRoleHandler(_managementApi, new AssignRoleCommandValidator(), _adminRemovals, _logger);
	}

	private AssignRoleHandler CreateHandler(UsersAndRolesCache usersCache)
	{
		return new AssignRoleHandler(_managementApi, new AssignRoleCommandValidator(), _adminRemovals, _logger,
			usersCache);
	}

	private sealed class CapturingLogger : ILogger<AssignRoleHandler>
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

/// <summary>How the Management API call behind a Role change handler ends in a test.</summary>
[SuppressMessage(
	"Maintainability", "CA1515", Justification = "It types the public theories' parameter, so it must be public.")]
public enum RoleCallOutcome
{
	Success,
	FailedResult,
	ThrownCancellation,
}

/// <summary>The callers a Role change handler is tested with.</summary>
internal static class Callers
{
	public static ClaimsPrincipal Admin(string id)
	{
		return new ClaimsPrincipal(new ClaimsIdentity(
			[new Claim(ClaimTypes.NameIdentifier, id), new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole)],
			"Test"));
	}

	public static ClaimsPrincipal NotAdmin(string caller, string id)
	{
		return caller switch
		{
			"signed out" => new ClaimsPrincipal(new ClaimsIdentity()),
			"signed in without the Admin Role" => new ClaimsPrincipal(new ClaimsIdentity(
				[new Claim(ClaimTypes.NameIdentifier, id), new Claim(ClaimTypes.Role, "Viewer")], "Test")),
			_ => new ClaimsPrincipal(new ClaimsIdentity(
				[new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole)], "Test")),
		};
	}
}
