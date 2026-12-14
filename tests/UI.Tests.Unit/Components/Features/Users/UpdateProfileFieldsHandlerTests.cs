// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UpdateProfileFieldsHandlerTests.cs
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

public class UpdateProfileFieldsHandlerTests
{
	private const string AdminId = "auth0|admin";
	private const string AdaId = "auth0|ada";
	private const string BoundaryMessage = "auth0-own-error-text-7d2a";

	private static readonly RoleSummary s_adminRole = new("rol_admin", ApplicationConstants.AdminRole);

	// Ada's Profile Fields before any change.
	private static readonly ProfileFields s_ada = new("Ada Lovelace", "Ada", "Lovelace", "countess",
		"https://example.com/ada.png", "ada@example.com");

	private readonly SettableTimeProvider _timeProvider = new(DateTimeOffset.UnixEpoch);

	// The caller holds the Admin Role in the Tenant, and Ada has all six Profile Fields, unless a test says otherwise.
	private readonly InMemoryTenant _tenant = new InMemoryTenant()
		.AddUser(new UserSummary(AdminId, "Grace Admin", "admin@example.com"))
		.AddUser(AdaId, s_ada)
		.AddRole(s_adminRole)
		.AddMember(s_adminRole.Id, AdminId);

	/// <summary>A command the validator refuses.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum InvalidCommand
	{
		BlankUserId,
		InvalidEmail,
		NothingToChange,
	}

	/// <summary>A caller who isn't confirmed as an Admin.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum NotConfirmed
	{
		SignedOut,
		SignedInWithoutTheAdminRole,
		AdminByClaimsWithNoUserId,
		AdminByClaimsTheTenantNoLongerHolds,
	}

	/// <summary>How the Management API call that updates the Profile Fields ends.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum UpdateCallOutcome
	{
		Success,
		FailedResult,
		ThrownCancellation,
	}

	public static TheoryData<InvalidCommand, string, string> InvalidCommands => new()
	{
		{ InvalidCommand.BlankUserId, "Profile.UserIdRequired", "Choose a User from the Users page." },
		{ InvalidCommand.InvalidEmail, "Profile.EmailInvalid", "Enter an email address, such as ada@example.com." },
		{
			InvalidCommand.NothingToChange, "Profile.NothingToChange",
			"Change at least one Profile Field before saving."
		},
	};

	public static TheoryData<NotConfirmed> CallersNotConfirmedAsAdmin =>
	[
		NotConfirmed.SignedOut, NotConfirmed.SignedInWithoutTheAdminRole, NotConfirmed.AdminByClaimsWithNoUserId,
		NotConfirmed.AdminByClaimsTheTenantNoLongerHolds,
	];

	public static TheoryData<string, string> UpdateFailures => new()
	{
		{
			"User.FieldNotEditable",
			"Auth0 won't change this User's profile, because their social or enterprise connection updates it at each " +
			"sign-in."
		},
		{ "User.NotFound", "The User wasn't found. They may have been deleted in Auth0." },
		{ "ManagementApi.RateLimited", "Auth0 is receiving too many requests. Wait a moment and try again." },
		{
			"ManagementApi.Forbidden",
			"The app isn't allowed to do that in Auth0. Check the Machine to Machine application's scopes."
		},
		{ "ManagementApi.Unavailable", "Auth0 couldn't be reached. Try again later." },
	};

	public static TheoryData<UpdateCallOutcome> UpdateCallOutcomes =>
		[UpdateCallOutcome.Success, UpdateCallOutcome.FailedResult, UpdateCallOutcome.ThrownCancellation];

	[Fact]
	public async Task HandleAsync_ValidCommand_ChangesTheSentFieldsAndKeepsTheBlankOnes()
	{
		// Arrange
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		UpdateProfileFieldsCommand command = new(AdaId, "Augusta Ada King", "Augusta", "", null, "   ",
			"augusta@example.com");

		// Act
		Result result = await CreateHandler(_tenant).HandleAsync(command, Admin(), cancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		(await _tenant.GetProfileFieldsAsync(AdaId, cancellationToken)).Value.Should().Be(new ProfileFields(
			"Augusta Ada King", "Augusta", "Lovelace", "countess", "https://example.com/ada.png", "augusta@example.com"));
		(await _tenant.ListUsersAsync(cancellationToken)).Value.Should().Equal(
			new UserSummary(AdminId, "Grace Admin", "admin@example.com"),
			new UserSummary(AdaId, "Augusta Ada King", "augusta@example.com"));
	}

	[Theory]
	[MemberData(nameof(InvalidCommands))]
	public async Task HandleAsync_InvalidCommand_FailsWithValidationCodeWithoutCallingManagementApi(
		InvalidCommand invalid, string code, string message)
	{
		// Arrange
		UpdateProfileFieldsCommand command = invalid switch
		{
			InvalidCommand.BlankUserId => new(" ", "Augusta Ada King", null, null, null, null, null),
			InvalidCommand.InvalidEmail => new(AdaId, null, null, null, null, null, "ada.example.com"),
			InvalidCommand.NothingToChange => new(AdaId, null, "", null, " ", null, null),
			_ => throw new ArgumentOutOfRangeException(nameof(invalid), invalid, null),
		};

		// Act
		Result result =
			await CreateHandler(_tenant).HandleAsync(command, Admin(), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(code, message));
		_tenant.Calls.Should().BeEmpty();
	}

	[Theory]
	[MemberData(nameof(CallersNotConfirmedAsAdmin))]
	public async Task HandleAsync_CallerNotConfirmedAsAdmin_FailsWithAdminRequiredWithoutUpdating(NotConfirmed who)
	{
		// Arrange
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		ClaimsPrincipal caller = who switch
		{
			NotConfirmed.SignedOut => new ClaimsPrincipal(new ClaimsIdentity()),
			NotConfirmed.SignedInWithoutTheAdminRole => new ClaimsPrincipal(new ClaimsIdentity(
				[new Claim(ClaimTypes.NameIdentifier, AdminId), new Claim(ClaimTypes.Role, "Viewer")], "Test")),
			NotConfirmed.AdminByClaimsWithNoUserId => new ClaimsPrincipal(new ClaimsIdentity(
				[new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole)], "Test")),
			NotConfirmed.AdminByClaimsTheTenantNoLongerHolds => Admin(),
			_ => throw new ArgumentOutOfRangeException(nameof(who), who, null),
		};
		if (who == NotConfirmed.AdminByClaimsTheTenantNoLongerHolds)
		{
			_tenant.RemoveMember(s_adminRole.Id, AdminId);
		}

		UpdateProfileFieldsCommand command = new(AdaId, "Augusta Ada King", null, null, null, null, null);

		// Act
		Result result = await CreateHandler(_tenant).HandleAsync(command, caller, cancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError("Admin.Required", "Only an Admin can change Roles."));
		_tenant.Calls.Should().NotContain(call => call.Call == ManagementApiCall.UpdateProfileFields);
		(await _tenant.GetProfileFieldsAsync(AdaId, cancellationToken)).Value.Should().Be(s_ada);
	}

	[Theory]
	[MemberData(nameof(UpdateFailures))]
	public async Task HandleAsync_UpdateFails_ReturnsThatFailure(string code, string message)
	{
		// Arrange
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		_tenant.Fail(ManagementApiCall.UpdateProfileFields, code);
		UpdateProfileFieldsCommand command = new(AdaId, "Augusta Ada King", null, null, null, null, null);

		// Act
		Result result = await CreateHandler(_tenant).HandleAsync(command, Admin(), cancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(code, message));
		(await _tenant.GetProfileFieldsAsync(AdaId, cancellationToken)).Value.Should().Be(s_ada);
	}

	// A failed or interrupted call may still have been applied in the Tenant, so the cache is cleared either way.
	[Theory]
	[MemberData(nameof(UpdateCallOutcomes))]
	public async Task HandleAsync_UpdateMade_NextUsersLoadReadsTheTenant(UpdateCallOutcome outcome)
	{
		// Arrange
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		UserSummary ada = new(AdaId, "Ada Lovelace", "ada@example.com");
		IManagementApi managementApi = Substitute.For<IManagementApi>();
		managementApi.ListUsersAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>([ada]));
		managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([s_adminRole]));
		managementApi.ListRoleMembersAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>([]));
		managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([s_adminRole]));
		Task<Result> update = outcome switch
		{
			UpdateCallOutcome.Success => Task.FromResult(Result.Ok()),
			UpdateCallOutcome.FailedResult =>
				Task.FromResult(Result.Fail(ManagementApiErrors.Unavailable, BoundaryMessage)),
			UpdateCallOutcome.ThrownCancellation => Task.FromException<Result>(new OperationCanceledException()),
			_ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null),
		};
		managementApi.UpdateProfileFieldsAsync(Arg.Any<string>(), Arg.Any<ProfileFields>(),
			Arg.Any<CancellationToken>()).Returns(update);
		// The clock never moves, so both loads fall within the cache's Duration.
		UsersAndRolesCache usersCache = new(managementApi, _timeProvider, NullLogger<UsersAndRolesCache>.Instance);
		GetUsersHandler getUsers = new(usersCache);
		await getUsers.HandleAsync(new GetUsersQuery(), cancellationToken);
		UpdateProfileFieldsHandler handler = new(managementApi, new UpdateProfileFieldsCommandValidator(),
			CreateAccess(managementApi), usersCache);
		UpdateProfileFieldsCommand command = new(AdaId, "Augusta Ada King", null, null, null, null, null);

		// Act
		Result? result = null;
		OperationCanceledException? cancelled = null;
		try
		{
			result = await handler.HandleAsync(command, Admin(), cancellationToken);
		}
		catch (OperationCanceledException exception)
		{
			cancelled = exception;
		}

		await getUsers.HandleAsync(new GetUsersQuery(), cancellationToken);

		// Assert
		if (outcome == UpdateCallOutcome.ThrownCancellation)
		{
			cancelled.Should().NotBeNull();
		}
		else
		{
			cancelled.Should().BeNull();
			result!.Success.Should().Be(outcome == UpdateCallOutcome.Success);
		}

		await managementApi.Received(1).UpdateProfileFieldsAsync(AdaId,
			new ProfileFields("Augusta Ada King", null, null, null, null, null), Arg.Any<CancellationToken>());
		await managementApi.Received(2).ListUsersAsync(Arg.Any<CancellationToken>());
	}

	private static ClaimsPrincipal Admin()
	{
		return new ClaimsPrincipal(new ClaimsIdentity(
			[new Claim(ClaimTypes.NameIdentifier, AdminId), new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole)],
			"Test"));
	}

	private UpdateProfileFieldsHandler CreateHandler(IManagementApi managementApi)
	{
		return new UpdateProfileFieldsHandler(managementApi, new UpdateProfileFieldsCommandValidator(),
			CreateAccess(managementApi),
			new UsersAndRolesCache(managementApi, _timeProvider, NullLogger<UsersAndRolesCache>.Instance));
	}

	private AdminAccess CreateAccess(IManagementApi managementApi)
	{
		return new AdminAccess(managementApi, _timeProvider, Options.Create(new AdminRevalidationOptions()),
			NullLogger<AdminAccess>.Instance);
	}
}
