// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     InMemoryTenantTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.InMemory.Tests.Unit
// =============================================

using System.Diagnostics.CodeAnalysis;

using Domain.Abstractions;

using UI.Components.Features.Users;

namespace UI.InMemory.Tests.Unit;

public class InMemoryTenantTests
{
	private const string MissingUserId = "auth0|missing";
	private const string MissingRoleId = "rol_missing";

	private static readonly UserSummary s_ada = new("auth0|ada", "Ada Lovelace", "ada@example.com");
	private static readonly UserSummary s_grace = new("auth0|grace", "Grace Hopper", "grace@example.com");
	private static readonly UserSummary s_alan = new("auth0|alan", "Alan Turing", null);

	private static readonly RoleSummary s_admin = new("rol_admin", "Admin");
	private static readonly RoleSummary s_viewer = new("rol_viewer", "Viewer");
	private static readonly RoleSummary s_editor = new("rol_editor", "Editor");

	private const string MaryId = "auth0|mary";

	// Mary's six Profile Fields as seeded.
	private static readonly ProfileFields s_mary = new("Mary Fairfax", "Mary", "Fairfax", "polymath",
		"https://example.com/mary.png", "mary@example.com");

	/// <summary>A call on a User's Profile Fields that the Tenant refuses.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum RefusedProfileCall
	{
		UpdateOfMissingUser,
		GetOfMissingUser,
		UpdateWithFailureSet,
		GetWithFailureSet,
	}

	public static TheoryData<RefusedProfileCall, string, string> RefusedProfileCalls => new()
	{
		{
			RefusedProfileCall.UpdateOfMissingUser, "User.NotFound",
			"The User wasn't found. They may have been deleted in Auth0."
		},
		{
			RefusedProfileCall.GetOfMissingUser, "User.NotFound",
			"The User wasn't found. They may have been deleted in Auth0."
		},
		{
			RefusedProfileCall.UpdateWithFailureSet, "User.FieldNotEditable",
			"Auth0 won't change this User's profile, because their social or enterprise connection updates it at each " +
			"sign-in."
		},
		{
			RefusedProfileCall.UpdateWithFailureSet, "ManagementApi.RateLimited",
			"Auth0 is receiving too many requests. Wait a moment and try again."
		},
		{
			RefusedProfileCall.GetWithFailureSet, "ManagementApi.Unavailable",
			"Auth0 couldn't be reached. Try again later."
		},
	};

	public static TheoryData<ManagementApiCall, string> FailureCases
	{
		get
		{
			string[] listCodes = [ManagementApiErrors.Forbidden, ManagementApiErrors.RateLimited,
				ManagementApiErrors.Unavailable];
			string[] changeCodes = [ManagementApiErrors.UserNotFound, ManagementApiErrors.RoleNotFound,
				ManagementApiErrors.Forbidden, ManagementApiErrors.RateLimited, ManagementApiErrors.Unavailable];
			TheoryData<ManagementApiCall, string> cases = [];
			foreach (string code in listCodes)
			{
				cases.Add(ManagementApiCall.ListUsers, code);
				cases.Add(ManagementApiCall.ListRoles, code);
				cases.Add(ManagementApiCall.ListRoleMembers, code);
				cases.Add(ManagementApiCall.ListUserRoles, code);
			}

			cases.Add(ManagementApiCall.ListRoleMembers, ManagementApiErrors.RoleNotFound);
			cases.Add(ManagementApiCall.ListUserRoles, ManagementApiErrors.UserNotFound);
			foreach (string code in changeCodes)
			{
				cases.Add(ManagementApiCall.AssignRole, code);
				cases.Add(ManagementApiCall.RemoveRole, code);
			}

			return cases;
		}
	}

	[Fact]
	public async Task Lists_SeededTenant_ReturnSeededUsersAndRoles()
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();

		// Act
		Result<IReadOnlyList<UserSummary>> users = await tenant.ListUsersAsync(TestContext.Current.CancellationToken);
		Result<IReadOnlyList<RoleSummary>> roles = await tenant.ListRolesAsync(TestContext.Current.CancellationToken);

		// Assert
		users.Success.Should().BeTrue();
		users.Value.Should().Equal(s_ada, s_grace, s_alan);
		roles.Success.Should().BeTrue();
		roles.Value.Should().Equal(s_admin, s_viewer, s_editor);
	}

	[Fact]
	public async Task ListRoleMembersAsyncAndListUserRolesAsync_SeededMemberships_ReturnEachSide()
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		// Act
		Result<IReadOnlyList<UserSummary>> viewers = await tenant.ListRoleMembersAsync(s_viewer.Id, cancellationToken);
		Result<IReadOnlyList<UserSummary>> editors = await tenant.ListRoleMembersAsync(s_editor.Id, cancellationToken);
		Result<IReadOnlyList<RoleSummary>> adaRoles = await tenant.ListUserRolesAsync(s_ada.Id, cancellationToken);
		Result<IReadOnlyList<RoleSummary>> alanRoles = await tenant.ListUserRolesAsync(s_alan.Id, cancellationToken);

		// Assert
		viewers.Value.Should().Equal(s_ada, s_grace);
		editors.Success.Should().BeTrue();
		editors.Value.Should().BeEmpty();
		adaRoles.Value.Should().Equal(s_admin, s_viewer);
		alanRoles.Success.Should().BeTrue();
		alanRoles.Value.Should().BeEmpty();
	}

	[Theory]
	[InlineData(ManagementApiCall.ListRoleMembers, true, false, ManagementApiErrors.RoleNotFound)]
	[InlineData(ManagementApiCall.ListUserRoles, false, true, ManagementApiErrors.UserNotFound)]
	[InlineData(ManagementApiCall.AssignRole, true, false, ManagementApiErrors.RoleNotFound)]
	[InlineData(ManagementApiCall.AssignRole, false, true, ManagementApiErrors.UserNotFound)]
	[InlineData(ManagementApiCall.AssignRole, false, false, ManagementApiErrors.RoleNotFound)]
	[InlineData(ManagementApiCall.RemoveRole, true, false, ManagementApiErrors.RoleNotFound)]
	[InlineData(ManagementApiCall.RemoveRole, false, true, ManagementApiErrors.UserNotFound)]
	[InlineData(ManagementApiCall.RemoveRole, false, false, ManagementApiErrors.RoleNotFound)]
	public async Task Calls_MissingUserOrRole_FailWithAuth0sNotFoundCodeAndMessage(ManagementApiCall call,
		bool userExists, bool roleExists, string code)
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();
		IReadOnlyList<Membership> before = tenant.Memberships;
		string userId = userExists ? s_ada.Id : MissingUserId;
		string roleId = roleExists ? s_admin.Id : MissingRoleId;

		// Act
		ResultError? error = await CallAsync(tenant, call, userId, roleId);

		// Assert
		error.Should().Be(new ResultError(code, MessageOf(code)));
		tenant.Memberships.Should().Equal(before);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task AssignRoleAsync_ExistingUserAndRole_SucceedsAndUserHoldsRoleOnce(bool alreadyHeld)
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		UserSummary user = alreadyHeld ? s_grace : s_alan;

		// Act
		Result result = await tenant.AssignRoleAsync(user.Id, s_viewer.Id, cancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		(await tenant.ListRoleMembersAsync(s_viewer.Id, cancellationToken)).Value!
			.Where(member => member.Id == user.Id).Should().ContainSingle().Which.Should().Be(user);
		(await tenant.ListUserRolesAsync(user.Id, cancellationToken)).Value.Should().ContainSingle()
			.Which.Should().Be(s_viewer);
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task RemoveRoleAsync_ExistingUserAndRole_SucceedsAndUserNoLongerHoldsRole(bool held)
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		RoleSummary role = held ? s_viewer : s_editor;
		IReadOnlyList<Membership> others = [.. tenant.Memberships
			.Where(membership => membership != new Membership(role.Id, s_ada.Id))];

		// Act
		Result result = await tenant.RemoveRoleAsync(s_ada.Id, role.Id, cancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		(await tenant.ListRoleMembersAsync(role.Id, cancellationToken)).Value.Should()
			.NotContain(member => member.Id == s_ada.Id);
		(await tenant.ListUserRolesAsync(s_ada.Id, cancellationToken)).Value.Should().NotContain(role);
		tenant.Memberships.Should().Equal(others);
	}

	[Theory]
	[MemberData(nameof(FailureCases))]
	public async Task Calls_FailureSetForCall_FailWithChosenCodeAndMessageAndChangeNothing(ManagementApiCall call,
		string code)
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();
		IReadOnlyList<Membership> before = tenant.Memberships;
		tenant.Fail(call, code);
		// Alan holds no Role and Ada holds Admin, so a successful assign or remove would change the memberships.
		string userId = call == ManagementApiCall.AssignRole ? s_alan.Id : s_ada.Id;

		// Act
		ResultError? first = await CallAsync(tenant, call, userId, s_admin.Id);
		ResultError? second = await CallAsync(tenant, call, userId, s_admin.Id);

		// Assert
		ResultError expected = new(code, MessageOf(code));
		first.Should().Be(expected);
		second.Should().Be(expected, "the failure holds every time");
		tenant.Memberships.Should().Equal(before);
	}

	[Fact]
	public async Task Calls_OneTimeFailure_FailsOnlyTheNextCall()
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		tenant.FailOnce(ManagementApiCall.ListUserRoles, ManagementApiErrors.Unavailable);

		// Act
		Result<IReadOnlyList<RoleSummary>> failed = await tenant.ListUserRolesAsync(s_alan.Id, cancellationToken);
		Result assigned = await tenant.AssignRoleAsync(s_alan.Id, s_editor.Id, cancellationToken);
		Result<IReadOnlyList<RoleSummary>> next = await tenant.ListUserRolesAsync(s_alan.Id, cancellationToken);

		// Assert
		failed.Error.Should().Be(
			new ResultError(ManagementApiErrors.Unavailable, ManagementApiErrors.UnavailableMessage));
		assigned.Success.Should().BeTrue();
		next.Success.Should().BeTrue();
		next.Value.Should().Equal(s_editor);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void Fail_CodeWithoutMessage_ThrowsArgumentOutOfRangeException(bool once)
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();

		// Act
		Action fail = once
			? () => tenant.FailOnce(ManagementApiCall.ListUsers, "Tenant.Unknown")
			: () => tenant.Fail(ManagementApiCall.ListUsers, "Tenant.Unknown");

		// Assert
		fail.Should().Throw<ArgumentOutOfRangeException>();
	}

	[Fact]
	public async Task Calls_AnyCall_AreRecordedInOrderWithArguments()
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		tenant.Fail(ManagementApiCall.ListRoles, ManagementApiErrors.RateLimited);
		tenant.AddUser(new UserSummary("auth0|new", "New User", null)).AddMember(s_editor.Id, "auth0|new");
		tenant.RemoveMember(s_editor.Id, "auth0|new");

		// Act
		await tenant.ListUsersAsync(cancellationToken);
		await tenant.ListRolesAsync(cancellationToken);
		await tenant.ListRoleMembersAsync(s_viewer.Id, cancellationToken);
		await tenant.ListUserRolesAsync(MissingUserId, cancellationToken);
		await tenant.AssignRoleAsync(s_alan.Id, s_editor.Id, cancellationToken);
		await tenant.RemoveRoleAsync(s_ada.Id, s_admin.Id, cancellationToken);

		// Assert
		tenant.Calls.Should().Equal(
			new RecordedCall(ManagementApiCall.ListUsers),
			new RecordedCall(ManagementApiCall.ListRoles),
			new RecordedCall(ManagementApiCall.ListRoleMembers, RoleId: s_viewer.Id),
			new RecordedCall(ManagementApiCall.ListUserRoles, UserId: MissingUserId),
			new RecordedCall(ManagementApiCall.AssignRole, s_alan.Id, s_editor.Id),
			new RecordedCall(ManagementApiCall.RemoveRole, s_ada.Id, s_admin.Id));
	}

	[Fact]
	public void AddMemberAndRemoveMember_FailureSetForRoleChanges_ChangeMembershipsAndRecordNoCall()
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();
		tenant.Fail(ManagementApiCall.AssignRole, ManagementApiErrors.Unavailable);
		tenant.Fail(ManagementApiCall.RemoveRole, ManagementApiErrors.Unavailable);
		Membership alanEditor = new(s_editor.Id, s_alan.Id);

		// Act
		Action add = () => tenant.AddMember(s_editor.Id, s_alan.Id);
		Action remove = () => tenant.RemoveMember(s_editor.Id, s_alan.Id);

		// Assert
		add.Should().NotThrow();
		tenant.Memberships.Should().Contain(alanEditor, "seeding isn't a Management API call, so no failure applies");
		remove.Should().NotThrow();
		tenant.Memberships.Should().NotContain(alanEditor);
		tenant.Calls.Should().BeEmpty("direct changes seed the Tenant and aren't recorded");
	}

	[Fact]
	public async Task CreateRoleAsync_NewName_AddsTheRoleAndReturnsIt()
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		// Act
		Result<RoleSummary> first = await tenant.CreateRoleAsync("Support", "Front-line staff", cancellationToken);
		IReadOnlyList<RecordedCall> callsAfterFirst = tenant.Calls;
		Result<RoleSummary> second = await tenant.CreateRoleAsync("Auditor", null, cancellationToken);

		// Assert
		first.Success.Should().BeTrue();
		first.Value!.Name.Should().Be("Support");
		first.Value.Id.Should().NotBeNullOrWhiteSpace();
		new[] { s_admin.Id, s_viewer.Id, s_editor.Id }.Should().NotContain(first.Value.Id);
		second.Success.Should().BeTrue();
		second.Value!.Name.Should().Be("Auditor");
		second.Value.Id.Should().NotBeNullOrWhiteSpace();
		new[] { s_admin.Id, s_viewer.Id, s_editor.Id, first.Value.Id }.Should().NotContain(second.Value.Id);
		(await tenant.ListRolesAsync(cancellationToken)).Value.Should()
			.Equal(s_admin, s_viewer, s_editor, first.Value, second.Value);
		callsAfterFirst.Should().Equal(new RecordedCall(ManagementApiCall.CreateRole, RoleName: "Support"));
	}

	[Theory]
	[InlineData("Viewer")]
	[InlineData("viewer")]
	public async Task CreateRoleAsync_NameAlreadyHeld_FailsWithRoleAlreadyExistsAndAddsNothing(string name)
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();

		// Act
		Result<RoleSummary> result = await tenant.CreateRoleAsync(name, null, TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError("Role.AlreadyExists", "A Role with that name already exists."));
		tenant.Roles.Should().Equal(s_admin, s_viewer, s_editor);
	}

	[Theory]
	[InlineData("ManagementApi.RateLimited", "Auth0 is receiving too many requests. Wait a moment and try again.")]
	[InlineData("ManagementApi.Forbidden",
		"The app isn't allowed to do that in Auth0. Check the Machine to Machine application's scopes.")]
	[InlineData("ManagementApi.Unavailable", "Auth0 couldn't be reached. Try again later.")]
	[InlineData("Role.AlreadyExists", "A Role with that name already exists.")]
	public async Task CreateRoleAsync_FailureSet_FailsWithChosenCodeAndAddsNothing(string code, string message)
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();
		tenant.Fail(ManagementApiCall.CreateRole, code);

		// Act
		Result<RoleSummary> result = await tenant.CreateRoleAsync("Support", null, TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(code, message));
		tenant.Roles.Should().Equal(s_admin, s_viewer, s_editor);
	}

	[Fact]
	public async Task UpdateProfileFieldsAsync_ExistingUser_ChangesSentFieldsAndListsTheNewNameAndEmail()
	{
		// Arrange
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		InMemoryTenant tenant = SeededTenant().AddUser(MaryId, s_mary);
		ProfileFields sent = new("Mary Somerville", null, "Somerville", null, null, "mary.somerville@example.com");

		// Act
		Result result = await tenant.UpdateProfileFieldsAsync(MaryId, sent, cancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		tenant.Calls.Should().Equal(
			new RecordedCall(ManagementApiCall.UpdateProfileFields, UserId: MaryId, Fields: sent));
		(await tenant.GetProfileFieldsAsync(MaryId, cancellationToken)).Value.Should().Be(new ProfileFields(
			"Mary Somerville", "Mary", "Somerville", "polymath", "https://example.com/mary.png",
			"mary.somerville@example.com"));
		(await tenant.ListUsersAsync(cancellationToken)).Value.Should().Equal(s_ada, s_grace, s_alan,
			new UserSummary(MaryId, "Mary Somerville", "mary.somerville@example.com"));
	}

	[Theory]
	[MemberData(nameof(RefusedProfileCalls))]
	public async Task ProfileFieldCalls_MissingUserOrFailureSet_FailWithCodeAndChangeNothing(
		RefusedProfileCall refused, string code, string message)
	{
		// Arrange
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		InMemoryTenant tenant = SeededTenant().AddUser(MaryId, s_mary);
		ProfileFields sent = new("Mary Somerville", null, null, null, null, null);
		if (refused == RefusedProfileCall.UpdateWithFailureSet)
		{
			tenant.Fail(ManagementApiCall.UpdateProfileFields, code);
		}
		else if (refused == RefusedProfileCall.GetWithFailureSet)
		{
			tenant.Fail(ManagementApiCall.GetProfileFields, code);
		}

		// Act
		Result result = refused switch
		{
			RefusedProfileCall.UpdateOfMissingUser =>
				await tenant.UpdateProfileFieldsAsync(MissingUserId, sent, cancellationToken),
			RefusedProfileCall.GetOfMissingUser =>
				await tenant.GetProfileFieldsAsync(MissingUserId, cancellationToken),
			RefusedProfileCall.UpdateWithFailureSet =>
				await tenant.UpdateProfileFieldsAsync(MaryId, sent, cancellationToken),
			RefusedProfileCall.GetWithFailureSet => await tenant.GetProfileFieldsAsync(MaryId, cancellationToken),
			_ => throw new ArgumentOutOfRangeException(nameof(refused), refused, null),
		};

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(code, message));
		tenant.ProfileFieldsOf(MaryId).Should().Be(s_mary);
		tenant.ProfileFieldsOf(MissingUserId).Should().BeNull();
		tenant.Users.Should().Equal(s_ada, s_grace, s_alan, new UserSummary(MaryId, "Mary Fairfax", "mary@example.com"));
	}

	// Ada holds Admin and Viewer, Grace holds Viewer, and Alan holds nothing; nobody holds Editor.
	private static InMemoryTenant SeededTenant()
	{
		return new InMemoryTenant()
			.AddUser(s_ada).AddUser(s_grace).AddUser(s_alan)
			.AddRole(s_admin).AddRole(s_viewer).AddRole(s_editor)
			.AddMember(s_admin.Id, s_ada.Id)
			.AddMember(s_viewer.Id, s_ada.Id)
			.AddMember(s_viewer.Id, s_grace.Id);
	}

	private static async Task<ResultError?> CallAsync(InMemoryTenant tenant, ManagementApiCall call, string userId,
		string roleId)
	{
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		return call switch
		{
			ManagementApiCall.ListUsers => (await tenant.ListUsersAsync(cancellationToken)).Error,
			ManagementApiCall.ListRoles => (await tenant.ListRolesAsync(cancellationToken)).Error,
			ManagementApiCall.ListRoleMembers => (await tenant.ListRoleMembersAsync(roleId, cancellationToken)).Error,
			ManagementApiCall.ListUserRoles => (await tenant.ListUserRolesAsync(userId, cancellationToken)).Error,
			ManagementApiCall.AssignRole => (await tenant.AssignRoleAsync(userId, roleId, cancellationToken)).Error,
			ManagementApiCall.RemoveRole => (await tenant.RemoveRoleAsync(userId, roleId, cancellationToken)).Error,
			_ => throw new ArgumentOutOfRangeException(nameof(call), call, null),
		};
	}

	private static string MessageOf(string code)
	{
		return code switch
		{
			ManagementApiErrors.RoleNotFound => ManagementApiErrors.RoleNotFoundMessage,
			ManagementApiErrors.UserNotFound => ManagementApiErrors.UserNotFoundMessage,
			ManagementApiErrors.RateLimited => ManagementApiErrors.RateLimitedMessage,
			ManagementApiErrors.Forbidden => ManagementApiErrors.ForbiddenMessage,
			ManagementApiErrors.Unavailable => ManagementApiErrors.UnavailableMessage,
			_ => throw new ArgumentOutOfRangeException(nameof(code), code, null),
		};
	}
}
