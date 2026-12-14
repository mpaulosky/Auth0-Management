// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     InMemoryTenant.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.InMemory
// =============================================

using System.Globalization;

using Domain.Abstractions;

using UI.Components.Features.Users;

namespace UI.InMemory;

/// <summary>
///   A Tenant held in memory behind <see cref="IManagementApi" />, for the preview and the tests: its Users, their
///   Profile Fields, its Roles and memberships are data, and it answers with the same failure codes, messages and
///   not-found order as
///   <see cref="Auth0ManagementApi" />. A chosen call can be made to fail with a chosen code, every time or once, and
///   every call it receives is recorded. Seeding and changing its data directly records nothing and never fails.
/// </summary>
/// <remarks>
///   Safe to call from several threads at once, as Blazor circuits do with a singleton. It doesn't simulate Auth0's
///   paging or its 1,000-User list limit.
/// </remarks>
public sealed class InMemoryTenant : IManagementApi
{
	// Everything below is guarded by _lock.
	private readonly Lock _lock = new();
	private readonly List<UserSummary> _users = [];

	// Each User's six Profile Fields, by their identifier. The name and the email are the ones _users lists.
	private readonly Dictionary<string, ProfileFields> _profileFields = new(StringComparer.Ordinal);
	private readonly List<RoleSummary> _roles = [];
	private readonly List<Membership> _memberships = [];
	private readonly List<RecordedCall> _calls = [];
	private readonly Dictionary<ManagementApiCall, (ResultError Error, bool Once)> _failures = [];
	private int _createdRoles;

	/// <summary>
	///   Gets the Users, in the order they were added.
	/// </summary>
	public IReadOnlyList<UserSummary> Users
	{
		get
		{
			lock (_lock)
			{
				return [.. _users];
			}
		}
	}

	/// <summary>
	///   Gets the Roles, in the order they were added.
	/// </summary>
	public IReadOnlyList<RoleSummary> Roles
	{
		get
		{
			lock (_lock)
			{
				return [.. _roles];
			}
		}
	}

	/// <summary>
	///   Gets who holds which Role, in the order the memberships were made.
	/// </summary>
	public IReadOnlyList<Membership> Memberships
	{
		get
		{
			lock (_lock)
			{
				return [.. _memberships];
			}
		}
	}

	/// <summary>
	///   Gets every <see cref="IManagementApi" /> call received so far, failed ones included, in order.
	/// </summary>
	public IReadOnlyList<RecordedCall> Calls
	{
		get
		{
			lock (_lock)
			{
				return [.. _calls];
			}
		}
	}

	/// <summary>
	///   Adds a User to the Tenant, with a name and an email as their only Profile Fields.
	/// </summary>
	/// <param name="user">The User, whose identifier no other User has.</param>
	/// <returns>This Tenant, to add more.</returns>
	public InMemoryTenant AddUser(UserSummary user)
	{
		ArgumentNullException.ThrowIfNull(user);

		return AddUser(user.Id, new ProfileFields(user.Name, null, null, null, null, user.Email));
	}

	/// <summary>
	///   Adds a User to the Tenant, with all their Profile Fields.
	/// </summary>
	/// <param name="userId">The User's identifier, which no other User has.</param>
	/// <param name="fields">The User's Profile Fields; a <see langword="null" /> one they don't have.</param>
	/// <returns>This Tenant, to add more.</returns>
	public InMemoryTenant AddUser(string userId, ProfileFields fields)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(userId);
		ArgumentNullException.ThrowIfNull(fields);

		lock (_lock)
		{
			if (FindUser(userId) is not null)
			{
				throw new ArgumentException($"The Tenant already has a User '{userId}'.", nameof(userId));
			}

			_users.Add(new UserSummary(userId, fields.Name, fields.Email));
			_profileFields[userId] = fields;
		}

		return this;
	}

	/// <summary>
	///   Gets a User's Profile Fields as the Tenant holds them now, without recording a call.
	/// </summary>
	/// <param name="userId">The User's identifier.</param>
	/// <returns>The User's Profile Fields, or <see langword="null" /> when the Tenant has no such User.</returns>
	public ProfileFields? ProfileFieldsOf(string userId)
	{
		lock (_lock)
		{
			return _profileFields.GetValueOrDefault(userId);
		}
	}

	/// <summary>
	///   Adds a Role to the Tenant.
	/// </summary>
	/// <param name="role">The Role, whose identifier no other Role has.</param>
	/// <returns>This Tenant, to add more.</returns>
	public InMemoryTenant AddRole(RoleSummary role)
	{
		ArgumentNullException.ThrowIfNull(role);

		lock (_lock)
		{
			if (FindRole(role.Id) is not null)
			{
				throw new ArgumentException($"The Tenant already has a Role '{role.Id}'.", nameof(role));
			}

			_roles.Add(role);
		}

		return this;
	}

	/// <summary>
	///   Makes a User hold a Role, unless they already do.
	/// </summary>
	/// <param name="roleId">The identifier of a Role the Tenant has.</param>
	/// <param name="userId">The identifier of a User the Tenant has.</param>
	/// <returns>This Tenant, to add more.</returns>
	public InMemoryTenant AddMember(string roleId, string userId)
	{
		lock (_lock)
		{
			RequireMembers(roleId, userId);
			Join(roleId, userId);
		}

		return this;
	}

	/// <summary>
	///   Makes a User no longer hold a Role, if they do.
	/// </summary>
	/// <param name="roleId">The identifier of a Role the Tenant has.</param>
	/// <param name="userId">The identifier of a User the Tenant has.</param>
	/// <returns>This Tenant, to change more.</returns>
	public InMemoryTenant RemoveMember(string roleId, string userId)
	{
		lock (_lock)
		{
			RequireMembers(roleId, userId);
			Leave(roleId, userId);
		}

		return this;
	}

	/// <summary>
	///   Makes every later <paramref name="call" /> fail with <paramref name="code" /> and its fixed message, and change
	///   nothing, as if the Management API had refused it.
	/// </summary>
	/// <param name="call">The call to fail.</param>
	/// <param name="code">A code from <see cref="ManagementApiErrors" />.</param>
	/// <returns>This Tenant.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="code" /> has no message in
	///   <see cref="ManagementApiErrors" />.</exception>
	public InMemoryTenant Fail(ManagementApiCall call, string code)
	{
		return SetFailure(call, code, once: false);
	}

	/// <summary>
	///   Makes only the next <paramref name="call" /> fail with <paramref name="code" /> and its fixed message; the one
	///   after it answers from the Tenant's data again. Setting it again before that call replaces it rather than adding a
	///   second failure.
	/// </summary>
	/// <param name="call">The call to fail.</param>
	/// <param name="code">A code from <see cref="ManagementApiErrors" />.</param>
	/// <returns>This Tenant.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="code" /> has no message in
	///   <see cref="ManagementApiErrors" />.</exception>
	public InMemoryTenant FailOnce(ManagementApiCall call, string code)
	{
		return SetFailure(call, code, once: true);
	}

	/// <inheritdoc />
	public Task<Result<IReadOnlyList<UserSummary>>> ListUsersAsync(CancellationToken cancellationToken)
	{
		lock (_lock)
		{
			ResultError? failure = Receive(new RecordedCall(ManagementApiCall.ListUsers));

			return Task.FromResult(failure is null
				? Result.Ok<IReadOnlyList<UserSummary>>([.. _users])
				: Result.Fail<IReadOnlyList<UserSummary>>(failure.Code, failure.Message));
		}
	}

	/// <inheritdoc />
	public Task<Result<IReadOnlyList<RoleSummary>>> ListRolesAsync(CancellationToken cancellationToken)
	{
		lock (_lock)
		{
			ResultError? failure = Receive(new RecordedCall(ManagementApiCall.ListRoles));

			return Task.FromResult(failure is null
				? Result.Ok<IReadOnlyList<RoleSummary>>([.. _roles])
				: Result.Fail<IReadOnlyList<RoleSummary>>(failure.Code, failure.Message));
		}
	}

	/// <inheritdoc />
	public Task<Result<IReadOnlyList<UserSummary>>> ListRoleMembersAsync(string roleId,
		CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(roleId);

		lock (_lock)
		{
			ResultError? failure = Receive(new RecordedCall(ManagementApiCall.ListRoleMembers, RoleId: roleId)) ??
				(FindRole(roleId) is null ? ManagementApiErrors.For(ManagementApiErrors.RoleNotFound) : null);
			if (failure is not null)
			{
				return Task.FromResult(Result.Fail<IReadOnlyList<UserSummary>>(failure.Code, failure.Message));
			}

			// Every membership names a User the Tenant has: AddMember and the Role changes check it.
			UserSummary[] members = [.. _memberships
				.Where(membership => string.Equals(membership.RoleId, roleId, StringComparison.Ordinal))
				.Select(membership => FindUser(membership.UserId)!)];

			return Task.FromResult(Result.Ok<IReadOnlyList<UserSummary>>(members));
		}
	}

	/// <inheritdoc />
	public Task<Result<IReadOnlyList<RoleSummary>>> ListUserRolesAsync(string userId,
		CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(userId);

		lock (_lock)
		{
			ResultError? failure = Receive(new RecordedCall(ManagementApiCall.ListUserRoles, UserId: userId)) ??
				(FindUser(userId) is null ? ManagementApiErrors.For(ManagementApiErrors.UserNotFound) : null);
			if (failure is not null)
			{
				return Task.FromResult(Result.Fail<IReadOnlyList<RoleSummary>>(failure.Code, failure.Message));
			}

			RoleSummary[] roles = [.. _roles.Where(role => Holds(role.Id, userId))];

			return Task.FromResult(Result.Ok<IReadOnlyList<RoleSummary>>(roles));
		}
	}

	/// <inheritdoc />
	public Task<Result> AssignRoleAsync(string userId, string roleId, CancellationToken cancellationToken)
	{
		return Task.FromResult(Change(new RecordedCall(ManagementApiCall.AssignRole, userId, roleId), Join));
	}

	/// <inheritdoc />
	public Task<Result> RemoveRoleAsync(string userId, string roleId, CancellationToken cancellationToken)
	{
		return Task.FromResult(Change(new RecordedCall(ManagementApiCall.RemoveRole, userId, roleId), Leave));
	}

	/// <inheritdoc />
	/// <remarks>
	///   A name a Role already has, ignoring case, is refused as the app refuses it, whether or not Auth0 would. The
	///   description isn't kept: nothing reads it back.
	/// </remarks>
	public Task<Result<RoleSummary>> CreateRoleAsync(string name, string? description,
		CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(name);

		lock (_lock)
		{
			ResultError? failure = Receive(new RecordedCall(ManagementApiCall.CreateRole, RoleName: name)) ??
				(_roles.Exists(role => string.Equals(role.Name, name, StringComparison.OrdinalIgnoreCase))
					? ManagementApiErrors.For(ManagementApiErrors.RoleAlreadyExists)
					: null);
			if (failure is not null)
			{
				return Task.FromResult(Result.Fail<RoleSummary>(failure.Code, failure.Message));
			}

			// A new identifier each time, past any a seeded Role already has.
			string id;
			do
			{
				id = string.Create(CultureInfo.InvariantCulture, $"rol_created_{++_createdRoles}");
			}
			while (FindRole(id) is not null);

			RoleSummary role = new(id, name);
			_roles.Add(role);

			return Task.FromResult(Result.Ok(role));
		}
	}

	/// <inheritdoc />
	public Task<Result<ProfileFields>> GetProfileFieldsAsync(string userId, CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(userId);

		lock (_lock)
		{
			ResultError? failure = Receive(new RecordedCall(ManagementApiCall.GetProfileFields, UserId: userId)) ??
				(FindUser(userId) is null ? ManagementApiErrors.For(ManagementApiErrors.UserNotFound) : null);

			// Every User the Tenant has was added with their Profile Fields.
			return Task.FromResult(failure is null
				? Result.Ok(_profileFields[userId])
				: Result.Fail<ProfileFields>(failure.Code, failure.Message));
		}
	}

	/// <inheritdoc />
	/// <remarks>
	///   It changes any existing User: it doesn't simulate a social or enterprise User whose profile Auth0 won't change.
	///   Set that failure with <see cref="Fail" /> and <see cref="ManagementApiErrors.FieldNotEditable" />.
	/// </remarks>
	public Task<Result> UpdateProfileFieldsAsync(string userId, ProfileFields fields,
		CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(userId);
		ArgumentNullException.ThrowIfNull(fields);

		lock (_lock)
		{
			// A set failure comes first, so a refused update changes nothing.
			ResultError? failure =
				Receive(new RecordedCall(ManagementApiCall.UpdateProfileFields, UserId: userId, Fields: fields)) ??
				(FindUser(userId) is null ? ManagementApiErrors.For(ManagementApiErrors.UserNotFound) : null);
			if (failure is not null)
			{
				return Task.FromResult(Result.Fail(failure.Code, failure.Message));
			}

			// Only the fields that were sent change, as in Auth0.
			ProfileFields before = _profileFields[userId];
			ProfileFields after = new(fields.Name ?? before.Name, fields.GivenName ?? before.GivenName,
				fields.FamilyName ?? before.FamilyName, fields.Nickname ?? before.Nickname,
				fields.Picture ?? before.Picture, fields.Email ?? before.Email);
			_profileFields[userId] = after;

			// The Users list shows the same name and email, so the User it lists changes with them.
			int index = _users.FindIndex(user => string.Equals(user.Id, userId, StringComparison.Ordinal));
			_users[index] = new UserSummary(userId, after.Name, after.Email);

			return Task.FromResult(Result.Ok());
		}
	}

	private InMemoryTenant SetFailure(ManagementApiCall call, string code, bool once)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(code);
		ResultError error = ManagementApiErrors.For(code);

		lock (_lock)
		{
			_failures[call] = (error, once);
		}

		return this;
	}

	// Records the call and returns the failure set for it, if any, spending a one-time failure. Callers hold _lock.
	private ResultError? Receive(RecordedCall call)
	{
		_calls.Add(call);
		if (!_failures.TryGetValue(call.Call, out (ResultError Error, bool Once) failure))
		{
			return null;
		}

		if (failure.Once)
		{
			_failures.Remove(call.Call);
		}

		return failure.Error;
	}

	// As Auth0 answers a Role change: a missing Role first, then a missing User. Assigning a held Role or removing an
	// unheld one isn't an error and changes nothing.
	private Result Change(RecordedCall call, Action<string, string> change)
	{
		// A Role change always names both.
		string userId = call.UserId!;
		string roleId = call.RoleId!;
		ArgumentException.ThrowIfNullOrWhiteSpace(userId);
		ArgumentException.ThrowIfNullOrWhiteSpace(roleId);

		lock (_lock)
		{
			ResultError? failure = Receive(call) ??
				(FindRole(roleId) is null ? ManagementApiErrors.For(ManagementApiErrors.RoleNotFound) : null) ??
				(FindUser(userId) is null ? ManagementApiErrors.For(ManagementApiErrors.UserNotFound) : null);
			if (failure is not null)
			{
				return Result.Fail(failure.Code, failure.Message);
			}

			change(roleId, userId);

			return Result.Ok();
		}
	}

	private void RequireMembers(string roleId, string userId)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(roleId);
		ArgumentException.ThrowIfNullOrWhiteSpace(userId);
		if (FindRole(roleId) is null)
		{
			throw new ArgumentException($"The Tenant has no Role '{roleId}'.", nameof(roleId));
		}

		if (FindUser(userId) is null)
		{
			throw new ArgumentException($"The Tenant has no User '{userId}'.", nameof(userId));
		}
	}

	private void Join(string roleId, string userId)
	{
		if (!Holds(roleId, userId))
		{
			_memberships.Add(new Membership(roleId, userId));
		}
	}

	private void Leave(string roleId, string userId)
	{
		_memberships.Remove(new Membership(roleId, userId));
	}

	private bool Holds(string roleId, string userId)
	{
		return _memberships.Contains(new Membership(roleId, userId));
	}

	private UserSummary? FindUser(string userId)
	{
		return _users.Find(user => string.Equals(user.Id, userId, StringComparison.Ordinal));
	}

	private RoleSummary? FindRole(string roleId)
	{
		return _roles.Find(role => string.Equals(role.Id, roleId, StringComparison.Ordinal));
	}
}
