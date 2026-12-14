// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     CreateRoleHandlerTests.cs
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

public class CreateRoleHandlerTests
{
	private const string AdminId = "auth0|admin";

	private static readonly RoleSummary s_adminRole = new("rol_admin", ApplicationConstants.AdminRole);
	private static readonly RoleSummary s_viewer = new("rol_viewer", "Viewer");

	private readonly SettableTimeProvider _timeProvider = new(DateTimeOffset.UnixEpoch);

	// The caller holds the Admin Role in the Tenant, which also holds a Viewer Role, unless a test says otherwise.
	private readonly InMemoryTenant _tenant = new InMemoryTenant()
		.AddUser(new UserSummary(AdminId, "Ada Admin", "admin@example.com"))
		.AddRole(s_adminRole)
		.AddRole(s_viewer)
		.AddMember(s_adminRole.Id, AdminId);

	public static TheoryData<NotAnAdmin> CallersWhoAreNotAdmins =>
		[NotAnAdmin.Visitor, NotAnAdmin.UserWithoutTheAdminRole, NotAnAdmin.AdminTheTenantNoLongerHolds];

	public static TheoryData<ManagementApiCall, string> CallFailures => new()
	{
		{ ManagementApiCall.ListRoles, "ManagementApi.RateLimited" },
		{ ManagementApiCall.ListRoles, "ManagementApi.Forbidden" },
		{ ManagementApiCall.ListRoles, "ManagementApi.Unavailable" },
		{ ManagementApiCall.CreateRole, "ManagementApi.RateLimited" },
		{ ManagementApiCall.CreateRole, "ManagementApi.Forbidden" },
		{ ManagementApiCall.CreateRole, "ManagementApi.Unavailable" },
		{ ManagementApiCall.CreateRole, "Role.AlreadyExists" },
	};

	public static TheoryData<CreateCallOutcome> CreateCallOutcomes =>
		[CreateCallOutcome.Success, CreateCallOutcome.Failed];

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	[InlineData("\t")]
	public async Task HandleAsync_BlankName_FailsWithNameRequiredBeforeAnyCall(string name)
	{
		// Arrange
		CreateRoleHandler handler = CreateHandler(_tenant);

		// Act
		Result<RoleSummary> result = await handler.HandleAsync(new CreateRoleCommand(name, null), Admin(),
			TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError("Role.NameRequired", "Enter a name for the Role."));
		_tenant.Calls.Should().BeEmpty();
	}

	[Theory]
	[InlineData(TooLongField.Name)]
	[InlineData(TooLongField.Description)]
	public async Task HandleAsync_ValueOverItsLimit_FailsWithThatFieldsCodeBeforeAnyCall(TooLongField field)
	{
		// Arrange
		CreateRoleCommand command = field switch
		{
			TooLongField.Name => new CreateRoleCommand(new string('a', 51), null),
			TooLongField.Description => new CreateRoleCommand("Support", new string('d', 141)),
			_ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
		};
		ResultError expected = field switch
		{
			TooLongField.Name => new ResultError("Role.NameTooLong", "Enter a Role name of at most 50 characters."),
			TooLongField.Description => new ResultError("Role.DescriptionTooLong",
				"Enter a description of at most 140 characters."),
			_ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
		};
		CreateRoleHandler handler = CreateHandler(_tenant);

		// Act
		Result<RoleSummary> result =
			await handler.HandleAsync(command, Admin(), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(expected);
		_tenant.Calls.Should().BeEmpty();
		_tenant.Roles.Should().Equal(s_adminRole, s_viewer);
	}

	[Theory]
	[MemberData(nameof(CallersWhoAreNotAdmins))]
	public async Task HandleAsync_CallerNotAnAdmin_FailsWithAdminRequiredAndCreatesNothing(NotAnAdmin who)
	{
		// Arrange
		ClaimsPrincipal caller = who switch
		{
			NotAnAdmin.Visitor => new ClaimsPrincipal(new ClaimsIdentity()),
			NotAnAdmin.UserWithoutTheAdminRole => new ClaimsPrincipal(new ClaimsIdentity(
				[new Claim(ClaimTypes.NameIdentifier, AdminId), new Claim(ClaimTypes.Role, "Viewer")], "Test")),
			NotAnAdmin.AdminTheTenantNoLongerHolds => Admin(),
			_ => throw new ArgumentOutOfRangeException(nameof(who), who, null),
		};
		if (who == NotAnAdmin.AdminTheTenantNoLongerHolds)
		{
			_tenant.RemoveMember(s_adminRole.Id, AdminId);
		}

		CreateRoleHandler handler = CreateHandler(_tenant);

		// Act
		Result<RoleSummary> result = await handler.HandleAsync(new CreateRoleCommand("Support", null), caller,
			TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError("Admin.Required", "Only an Admin can change Roles."));
		_tenant.Roles.Should().Equal(s_adminRole, s_viewer);
		_tenant.Calls.Should().NotContain(call => call.Call == ManagementApiCall.CreateRole);
	}

	[Theory]
	[InlineData("Viewer")]
	[InlineData("viewer")]
	[InlineData("  Viewer ")]
	public async Task HandleAsync_NameAlreadyInTenant_FailsWithRoleAlreadyExistsWithoutCreating(string name)
	{
		// Arrange
		CreateRoleHandler handler = CreateHandler(_tenant);

		// Act
		Result<RoleSummary> result = await handler.HandleAsync(new CreateRoleCommand(name, null), Admin(),
			TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError("Role.AlreadyExists", "A Role with that name already exists."));
		_tenant.Roles.Should().Equal(s_adminRole, s_viewer);
		_tenant.Calls.Should().NotContain(call => call.Call == ManagementApiCall.CreateRole);
	}

	[Fact]
	public async Task HandleAsync_AdminWithNewName_CreatesTheRoleWithTheTrimmedName()
	{
		// Arrange
		CreateRoleHandler handler = CreateHandler(_tenant);
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		// Act
		Result<RoleSummary> result =
			await handler.HandleAsync(new CreateRoleCommand("  Support  ", null), Admin(), cancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		result.Value!.Name.Should().Be("Support");
		result.Value.Id.Should().NotBeNullOrWhiteSpace();
		IReadOnlyList<RoleSummary> roles = (await _tenant.ListRolesAsync(cancellationToken)).Value!;
		roles.Should().HaveCount(3);
		roles.Should().ContainSingle(role => role.Name == "Support").Which.Id.Should().Be(result.Value.Id);
	}

	[Theory]
	[InlineData(" Front-line staff ", "Front-line staff")]
	[InlineData(null, null)]
	[InlineData("   ", null)]
	public async Task HandleAsync_Description_SendsItTrimmedOrNoneWhenBlank(string? description, string? sent)
	{
		// Arrange
		IManagementApi managementApi = Substitute.For<IManagementApi>();
		managementApi.ListUserRolesAsync(AdminId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([s_adminRole]));
		managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([]));
		managementApi.CreateRoleAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
			.Returns(Result.Ok(new RoleSummary("rol_support", "Support")));
		CreateRoleHandler handler = CreateHandler(managementApi);

		// Act
		Result<RoleSummary> result = await handler.HandleAsync(new CreateRoleCommand("Support", description), Admin(),
			TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		await managementApi.Received(1)
			.CreateRoleAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
		await managementApi.Received(1).CreateRoleAsync(Arg.Is("Support"),
			Arg.Is<string?>(value => value == sent), Arg.Any<CancellationToken>());
	}

	[Theory]
	[MemberData(nameof(CallFailures))]
	public async Task HandleAsync_ManagementApiCallFails_ReturnsThatFailureAndCreatesNothing(ManagementApiCall call,
		string code)
	{
		// Arrange
		_tenant.Fail(call, code);
		CreateRoleHandler handler = CreateHandler(_tenant);

		// Act
		Result<RoleSummary> result = await handler.HandleAsync(new CreateRoleCommand("Support", null), Admin(),
			TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(ManagementApiErrors.For(code));
		_tenant.Roles.Should().Equal(s_adminRole, s_viewer);
		if (call == ManagementApiCall.ListRoles)
		{
			_tenant.Calls.Should().NotContain(recorded => recorded.Call == ManagementApiCall.CreateRole);
		}
	}

	[Theory]
	[MemberData(nameof(CreateCallOutcomes))]
	public async Task HandleAsync_CreateCallMade_ClearsTheUsersAndRolesCache(CreateCallOutcome outcome)
	{
		// Arrange
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		// The clock never moves, so both reads fall within the cache's Duration.
		UsersAndRolesCache cache = new(_tenant, _timeProvider, NullLogger<UsersAndRolesCache>.Instance);
		await cache.GetAsync(cancellationToken);
		_tenant.AddRole(new RoleSummary("rol_auditor", "Auditor"));
		if (outcome == CreateCallOutcome.Failed)
		{
			_tenant.Fail(ManagementApiCall.CreateRole, ManagementApiErrors.Unavailable);
		}

		CreateRoleHandler handler = new(_tenant, new CreateRoleCommandValidator(), CreateAccess(_tenant), cache);

		// Act
		Result<RoleSummary> result =
			await handler.HandleAsync(new CreateRoleCommand("Support", null), Admin(), cancellationToken);

		// Assert
		result.Success.Should().Be(outcome == CreateCallOutcome.Success);
		Result<UsersAndRoles> list = await cache.GetAsync(cancellationToken);
		string[] expected = outcome == CreateCallOutcome.Success
			? ["Admin", "Auditor", "Support", "Viewer"]
			: ["Admin", "Auditor", "Viewer"];
		list.Value!.Roles.Select(role => role.Name).Should().Equal(expected);
	}

	private static ClaimsPrincipal Admin()
	{
		return new ClaimsPrincipal(new ClaimsIdentity(
			[new Claim(ClaimTypes.NameIdentifier, AdminId), new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole)],
			"Test"));
	}

	private CreateRoleHandler CreateHandler(IManagementApi managementApi)
	{
		return new CreateRoleHandler(managementApi, new CreateRoleCommandValidator(), CreateAccess(managementApi),
			new UsersAndRolesCache(managementApi, _timeProvider, NullLogger<UsersAndRolesCache>.Instance));
	}

	private AdminAccess CreateAccess(IManagementApi managementApi)
	{
		return new AdminAccess(managementApi, _timeProvider, Options.Create(new AdminRevalidationOptions()),
			NullLogger<AdminAccess>.Instance);
	}
}

/// <summary>The callers a Role's creation is refused for.</summary>
[SuppressMessage(
	"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
public enum NotAnAdmin
{
	Visitor,
	UserWithoutTheAdminRole,
	AdminTheTenantNoLongerHolds,
}

/// <summary>How the Management API call that creates a Role ends in a test.</summary>
[SuppressMessage(
	"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
public enum CreateCallOutcome
{
	Success,
	Failed,
}

/// <summary>The field of a Role's creation that's one character over its limit in a test.</summary>
[SuppressMessage(
	"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
public enum TooLongField
{
	Name,
	Description,
}
