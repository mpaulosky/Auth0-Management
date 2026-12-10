// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ChangeRoleHandlerTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using UI.Components.Features.Users;
using UI.InMemory;

using TestContext = Xunit.TestContext;

namespace UI.Tests.Unit.Components.Features.Users;

public class ChangeRoleHandlerTests
{
	private const string AdminId = "auth0|admin";
	private const string AdaId = "auth0|ada";
	private const string AdminRoleId = "rol_admin";
	private const string ViewerRoleId = "rol_viewer";
	private const string BoundaryMessage = "a failure message from the boundary";

	private readonly SettableTimeProvider _timeProvider = new(DateTimeOffset.UnixEpoch);
	private readonly IManagementApi _managementApi = Substitute.For<IManagementApi>();

	// The Tenant the moved tests run against: the caller and Ada hold the Admin Role, and no one holds Viewer, unless a
	// test says otherwise. The stub below answers the same way for the tests that keep it.
	private readonly InMemoryTenant _tenant = new InMemoryTenant()
		.AddUser(new UserSummary(AdminId, "Ada Admin", "admin@example.com"))
		.AddUser(new UserSummary(AdaId, "Ada Lovelace", "ada@example.com"))
		.AddRole(new RoleSummary(AdminRoleId, ApplicationConstants.AdminRole))
		.AddRole(new RoleSummary(ViewerRoleId, "Viewer"))
		.AddMember(AdminRoleId, AdminId)
		.AddMember(AdminRoleId, AdaId);

	public ChangeRoleHandlerTests()
	{
		// The caller still holds the Admin Role in the Tenant unless a test says otherwise.
		_managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([new RoleSummary(AdminRoleId, ApplicationConstants.AdminRole)]));

		_managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>(
			[
				new RoleSummary(AdminRoleId, ApplicationConstants.AdminRole),
				new RoleSummary(ViewerRoleId, "Viewer"),
			]));
		_managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Ok());
		_managementApi.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Ok());

		// The caller and Ada hold the Admin Role in the Tenant unless a test says otherwise.
		_managementApi.ListRoleMembersAsync(AdminRoleId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>(
			[
				new UserSummary(AdminId, "Ada Admin", "admin@example.com"),
				new UserSummary(AdaId, "Ada Lovelace", "ada@example.com"),
			]));
	}

	public static TheoryData<RoleChange, string, string> ValidChanges => new()
	{
		{ RoleChange.Assign, AdaId, ViewerRoleId },
		{ RoleChange.Assign, AdminId, ViewerRoleId },
		{ RoleChange.Remove, AdaId, ViewerRoleId },
		{ RoleChange.Remove, AdminId, ViewerRoleId },
	};

	public static TheoryData<RoleChange, string, string, string> InvalidCommands => new()
	{
		{ RoleChange.Assign, "", ViewerRoleId, "User.IdRequired" },
		{ RoleChange.Assign, AdaId, " ", "Role.IdRequired" },
		{ RoleChange.Remove, "", ViewerRoleId, "User.IdRequired" },
		{ RoleChange.Remove, AdaId, " ", "Role.IdRequired" },
	};

	// "tenant" is a caller whose claims say Admin but whom the Tenant no longer assigns the Admin Role; the others are
	// refused by their claims.
	public static TheoryData<RoleChange, string> UnconfirmedCallers
	{
		get
		{
			TheoryData<RoleChange, string> data = [];
			foreach (RoleChange change in new[] { RoleChange.Assign, RoleChange.Remove })
			{
				data.Add(change, "tenant");
				data.Add(change, "signed out");
				data.Add(change, "signed in without the Admin Role");
				data.Add(change, "an Admin without a User id");
			}

			return data;
		}
	}

	public static TheoryData<RoleChange, string> WriteFailures
	{
		get
		{
			TheoryData<RoleChange, string> data = [];
			foreach (RoleChange change in new[] { RoleChange.Assign, RoleChange.Remove })
			{
				foreach (string code in new[]
					{
						ManagementApiErrors.UserNotFound, ManagementApiErrors.RoleNotFound,
						ManagementApiErrors.RateLimited, ManagementApiErrors.Forbidden, ManagementApiErrors.Unavailable,
					})
				{
					data.Add(change, code);
				}
			}

			return data;
		}
	}

	public static TheoryData<RoleChange, RoleCallOutcome> WriteOutcomes
	{
		get
		{
			TheoryData<RoleChange, RoleCallOutcome> data = [];
			foreach (RoleChange change in new[] { RoleChange.Assign, RoleChange.Remove })
			{
				data.Add(change, RoleCallOutcome.Success);
				data.Add(change, RoleCallOutcome.FailedResult);
				data.Add(change, RoleCallOutcome.ThrownCancellation);
			}

			return data;
		}
	}

	// The other holders of the Admin Role besides the target: none with a non-blank id.
	public static TheoryData<string?, bool> LastHolderLists => new()
	{
		{ "only the target", true },
		{ "no one", false },
		{ null, true },
		{ "", true },
		{ " ", true },
		{ "\t", true },
		{ " ", false },
	};

	public static TheoryData<bool> WithBlankIdHolder => [false, true];

	public static TheoryData<string> NonAdminRemovalTargets => [AdaId, AdminId];

	public static TheoryData<string, string> GuardLookupFailures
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

	[Theory]
	[MemberData(nameof(ValidChanges))]
	public async Task HandleAsync_ValidChange_WritesThroughMatchingManagementApiCallAndSucceeds(RoleChange change,
		string userId, string roleId)
	{
		// Arrange
		if (change == RoleChange.Remove)
		{
			_tenant.AddMember(roleId, userId);
		}

		ChangeRoleCommand command = new(userId, roleId, change);
		List<Membership> expected = [.. _tenant.Memberships];
		Membership changed = new(roleId, userId);
		if (change == RoleChange.Assign)
		{
			expected.Add(changed);
		}
		else
		{
			expected.Remove(changed);
		}

		// Act
		Result result = await CreateHandler(_tenant).HandleAsync(command, Callers.Admin(AdminId),
			TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		_tenant.Memberships.Should().BeEquivalentTo(expected);
	}

	[Theory]
	[MemberData(nameof(InvalidCommands))]
	public async Task HandleAsync_InvalidCommand_FailsWithValidationCodeWithoutCallingManagementApi(RoleChange change,
		string userId, string roleId, string expectedCode)
	{
		// Arrange
		ChangeRoleCommand command = new(userId, roleId, change);

		// Act
		Result result = await CreateHandler(_tenant).HandleAsync(command,
			Callers.Admin(AdminId), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error!.Code.Should().Be(expectedCode);
		_tenant.Calls.Should().BeEmpty();
	}

	[Theory]
	[MemberData(nameof(UnconfirmedCallers))]
	public async Task HandleAsync_CallerNotConfirmedAsAdmin_FailsWithAdminRequiredWithoutWriting(RoleChange change,
		string caller)
	{
		// Arrange
		ClaimsPrincipal admin;
		if (caller == "tenant")
		{
			// The circuit's claim still says Admin, but the Tenant has since removed the Role.
			_tenant.RemoveMember(AdminRoleId, AdminId).AddMember(ViewerRoleId, AdminId);
			admin = Callers.Admin(AdminId);
		}
		else
		{
			admin = Callers.NotAdmin(caller, AdminId);
		}

		if (change == RoleChange.Remove)
		{
			_tenant.AddMember(ViewerRoleId, AdaId);
		}

		List<Membership> before = [.. _tenant.Memberships];

		// Act
		Result result = await CreateHandler(_tenant).HandleAsync(new ChangeRoleCommand(AdaId, ViewerRoleId, change),
			admin, TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(RoleChangeErrors.AdminRequired, RoleChangeErrors.AdminRequiredMessage));
		_tenant.Memberships.Should().BeEquivalentTo(before);
		if (caller == "tenant")
		{
			_tenant.Calls.Should().Contain(new RecordedCall(ManagementApiCall.ListUserRoles, UserId: AdminId));
		}

		(await IsRemovalRememberedAsync()).Should().Be(caller == "tenant");
	}

	[Theory]
	[MemberData(nameof(WriteFailures))]
	public async Task HandleAsync_WriteFails_ReturnsThatFailure(RoleChange change, string code)
	{
		// Arrange
		if (change == RoleChange.Assign)
		{
			_tenant.Fail(ManagementApiCall.AssignRole, code);
		}
		else
		{
			_tenant.AddMember(ViewerRoleId, AdaId).Fail(ManagementApiCall.RemoveRole, code);
		}

		List<Membership> before = [.. _tenant.Memberships];

		// Act
		Result result = await CreateHandler(_tenant).HandleAsync(new ChangeRoleCommand(AdaId, ViewerRoleId, change),
			Callers.Admin(AdminId), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(ManagementApiErrors.For(code));
		_tenant.Memberships.Should().BeEquivalentTo(before);
	}

	// A failed or interrupted call may still have been applied in the Tenant, so the cache is cleared either way.
	[Theory]
	[MemberData(nameof(WriteOutcomes))]
	public async Task HandleAsync_WriteMade_NextUsersLoadReadsTheTenant(RoleChange change, RoleCallOutcome outcome)
	{
		// Arrange
		UserSummary ada = new(AdaId, "Ada Lovelace", "ada@example.com");
		_managementApi.ListUsersAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>([ada]));
		_managementApi.ListRoleMembersAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>([ada]));
		Task<Result> write = outcome switch
		{
			RoleCallOutcome.Success => Task.FromResult(Result.Ok()),
			RoleCallOutcome.FailedResult => Task.FromResult(Result.Fail(ManagementApiErrors.Unavailable, BoundaryMessage)),
			RoleCallOutcome.ThrownCancellation => Task.FromException<Result>(new OperationCanceledException()),
			_ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null),
		};
		_managementApi.AssignRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(write);
		_managementApi.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(write);
		UsersAndRolesCache usersCache = new(_managementApi, new SettableTimeProvider(DateTimeOffset.UnixEpoch),
			NullLogger<UsersAndRolesCache>.Instance);
		GetUsersHandler getUsers = new(usersCache);
		await getUsers.HandleAsync(new GetUsersQuery(), TestContext.Current.CancellationToken);

		// Act
		Result? result = null;
		OperationCanceledException? cancelled = null;
		try
		{
			result = await CreateHandler(usersCache).HandleAsync(new ChangeRoleCommand(AdaId, ViewerRoleId, change),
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

		if (change == RoleChange.Assign)
		{
			await _managementApi.Received(1).AssignRoleAsync(AdaId, ViewerRoleId, Arg.Any<CancellationToken>());
		}
		else
		{
			await _managementApi.Received(1).RemoveRoleAsync(AdaId, ViewerRoleId, Arg.Any<CancellationToken>());
		}

		await _managementApi.Received(2).ListUsersAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task HandleAsync_UndefinedChange_ThrowsWithoutCallingManagementApi()
	{
		// Arrange
		ChangeRoleCommand command = new(AdaId, ViewerRoleId, (RoleChange)42);

		// Act
		Func<Task> act = () => CreateHandler(_tenant).HandleAsync(command, Callers.Admin(AdminId),
			TestContext.Current.CancellationToken);

		// Assert
		await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
		_tenant.Calls.Should().BeEmpty();
	}

	[Fact]
	public async Task HandleAsync_AssignAdminRole_AssignsWithoutAdminRoleGuard()
	{
		// Arrange
		_tenant.RemoveMember(AdminRoleId, AdaId)
			.Fail(ManagementApiCall.ListRoles, ManagementApiErrors.Unavailable)
			.Fail(ManagementApiCall.ListRoleMembers, ManagementApiErrors.Unavailable);

		// Act
		Result result = await CreateHandler(_tenant).HandleAsync(
			new ChangeRoleCommand(AdaId, AdminRoleId, RoleChange.Assign), Callers.Admin(AdminId),
			TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		_tenant.Memberships.Should().Contain(new Membership(AdminRoleId, AdaId));
	}

	[Fact]
	public async Task HandleAsync_RemoveOwnAdminRole_FailsWithOwnAdminRemovalWithoutRemoving()
	{
		// Arrange
		ChangeRoleCommand command = new(AdminId, AdminRoleId, RoleChange.Remove);

		// Act
		Result result = await CreateHandler(_tenant).HandleAsync(command, Callers.Admin(AdminId),
			TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(
			new ResultError(RoleChangeErrors.OwnAdminRemoval, RoleChangeErrors.OwnAdminRemovalMessage));
		result.Error!.Code.Should().Be("Role.OwnAdminRemoval");
		result.Error.Message.Should().Be("You can't remove your own Admin Role.");
		_tenant.Memberships.Should().Contain(new Membership(AdminRoleId, AdminId));
	}

	[Theory]
	[MemberData(nameof(LastHolderLists))]
	public async Task HandleAsync_RemoveAdminRoleFromLastHolder_FailsWithLastAdminRemovalWithoutRemoving(
		string? otherHolder, bool withTarget)
	{
		// Arrange
		List<UserSummary> holders = [];
		if (withTarget)
		{
			holders.Add(new UserSummary(AdaId, "Ada Lovelace", "ada@example.com"));
		}

		if (otherHolder is not ("only the target" or "no one"))
		{
			holders.Add(new UserSummary(otherHolder!, "No Id", "no-id@example.com"));
		}

		_managementApi.ListRoleMembersAsync(AdminRoleId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>(holders));

		// Act
		Result result = await CreateHandler().HandleAsync(new ChangeRoleCommand(AdaId, AdminRoleId, RoleChange.Remove),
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

	[Theory]
	[MemberData(nameof(WithBlankIdHolder))]
	public async Task HandleAsync_RemoveAdminRoleWithAnotherHolder_Removes(bool withBlankIdHolder)
	{
		// Arrange
		List<UserSummary> holders = [new UserSummary(AdaId, "Ada Lovelace", "ada@example.com")];
		if (withBlankIdHolder)
		{
			holders.Add(new UserSummary(" ", "No Id", "no-id@example.com"));
		}

		holders.Add(new UserSummary(AdminId, "Ada Admin", "admin@example.com"));
		_managementApi.ListRoleMembersAsync(AdminRoleId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>(holders));

		// Act
		Result result = await CreateHandler().HandleAsync(new ChangeRoleCommand(AdaId, AdminRoleId, RoleChange.Remove),
			Callers.Admin(AdminId), TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		await _managementApi.Received(1)
			.RemoveRoleAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
		await _managementApi.Received(1).RemoveRoleAsync(AdaId, AdminRoleId, Arg.Any<CancellationToken>());
	}

	[Theory]
	[MemberData(nameof(NonAdminRemovalTargets))]
	public async Task HandleAsync_RemoveRoleThatIsNotAdminRole_RemovesWithoutReadingRoleUsers(string userId)
	{
		// Arrange
		_tenant.AddMember(ViewerRoleId, userId);
		ChangeRoleCommand command = new(userId, ViewerRoleId, RoleChange.Remove);

		// Act
		Result result = await CreateHandler(_tenant).HandleAsync(command, Callers.Admin(AdminId),
			TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		_tenant.Memberships.Should().NotContain(new Membership(ViewerRoleId, userId));
		_tenant.Calls.Should().NotContain(call => call.Call == ManagementApiCall.ListRoleMembers);
	}

	[Theory]
	[MemberData(nameof(GuardLookupFailures))]
	public async Task HandleAsync_RemovalGuardLookupFails_ReturnsThatFailureWithoutRemoving(string failingLookup,
		string code)
	{
		// Arrange
		_tenant.Fail(failingLookup == "roles" ? ManagementApiCall.ListRoles : ManagementApiCall.ListRoleMembers, code);

		// Act
		Result result = await CreateHandler(_tenant).HandleAsync(
			new ChangeRoleCommand(AdaId, AdminRoleId, RoleChange.Remove), Callers.Admin(AdminId),
			TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(ManagementApiErrors.For(code));
		_tenant.Memberships.Should().Contain(new Membership(AdminRoleId, AdaId));
	}

	private ChangeRoleHandler CreateHandler()
	{
		return new ChangeRoleHandler(_managementApi, new ChangeRoleCommandValidator(),
			CreateAccess(_managementApi), CreateCache(_managementApi));
	}

	private ChangeRoleHandler CreateHandler(InMemoryTenant tenant)
	{
		return new ChangeRoleHandler(tenant, new ChangeRoleCommandValidator(),
			CreateAccess(tenant), CreateCache(tenant));
	}

	// The module CreateAccess built last, whose remembered removals a test reads back.
	private AdminAccess? _adminAccess;

	private AdminAccess CreateAccess(IManagementApi managementApi)
	{
		_adminAccess = new AdminAccess(managementApi, _timeProvider, Options.Create(new AdminRevalidationOptions()),
			NullLogger<AdminAccess>.Instance);

		return _adminAccess;
	}

	// A cookie session checked just now and signed in at an unknown time: only a remembered removal ends it, and
	// neither answer asks the Tenant.
	private async Task<bool> IsRemovalRememberedAsync()
	{
		AdminSessionVerdict verdict = await _adminAccess!.CheckSessionAsync(Callers.Admin(AdminId),
			new CookieSessionTimes(SignedInAt: null, LastCheck: _timeProvider.Now), TestContext.Current.CancellationToken);

		return verdict == AdminSessionVerdict.Ended;
	}

	private static UsersAndRolesCache CreateCache(IManagementApi managementApi)
	{
		return new UsersAndRolesCache(managementApi, TimeProvider.System, NullLogger<UsersAndRolesCache>.Instance);
	}

	private ChangeRoleHandler CreateHandler(UsersAndRolesCache usersCache)
	{
		return new ChangeRoleHandler(_managementApi, new ChangeRoleCommandValidator(),
			CreateAccess(_managementApi), usersCache);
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
