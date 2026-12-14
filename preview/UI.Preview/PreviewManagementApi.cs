// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     PreviewManagementApi.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Preview
// =============================================

using Domain.Abstractions;

using UI.Components.Features.Users;
using UI.InMemory;

namespace UI.Preview;

// Made-up Users and Roles, chosen to show the awkward cases: a long email, no name, no email and no Roles, held in an
// InMemoryTenant that answers as Auth0 does. Each instance keeps its own Tenant, so assigning and removing Roles shows
// on the next load without leaking into another preview host. A successful Role change to the reload-fails User
// (ReloadFailsUserId) makes the next Users load fail once as unreachable, so the page's "the list couldn't be
// refreshed" alert can be previewed too; the load after that succeeds and shows the change. A Role change to the
// change-fails User (ChangeFailsUserId) is refused as rate limited, so the page's failed-change alert can be previewed
// too.
#pragma warning disable CA1812 // Created by dependency injection.
internal sealed class PreviewManagementApi : IManagementApi
#pragma warning restore CA1812
{
	public const string AdminId = "auth0|preview-admin";
	public const string AdminName = "Preview Admin";

	// A Role change to this User succeeds, and the Users load after it fails once with ManagementApi.Unavailable.
	// Removing a Role they don't hold counts too: as in Auth0, it isn't an error, so it succeeds and arms the failed
	// reload like any other change.
	public const string ReloadFailsUserId = "auth0|reload-fails";

	// Every Role change to this User fails with ManagementApi.RateLimited and changes nothing.
	public const string ChangeFailsUserId = "auth0|change-fails";

	private static readonly UserSummary[] Users =
	[
		new(AdminId, AdminName, "admin@tenant.example"),
		new("auth0|ada", "Ada Lovelace", "ada@tenant.example"),
		new("auth0|long", "Bartholomew Featherstonehaugh-Worthington the Third",
			"bartholomew.featherstonehaugh-worthington@a-rather-long-subdomain.tenant.example"),
		new("auth0|noname", null, "no-name@tenant.example"),
		new("auth0|noemail", "Grace Hopper", null),
		new("auth0|noroles", "Alan Turing", "alan@tenant.example"),
		new(ReloadFailsUserId, "Katherine Johnson", "katherine@tenant.example"),
		new(ChangeFailsUserId, "Margaret Hamilton", "margaret@tenant.example"),
	];

	private static readonly Dictionary<string, UserSummary[]> InitialMembers = new(StringComparer.Ordinal)
	{
		["rol_admin"] = [Users[0], Users[1]],
		["rol_editor"] = [Users[1], Users[2], Users[4]],
		["rol_viewer"] = [Users[1], Users[2], Users[3], Users[6], Users[7]],
	};

	private static readonly RoleSummary[] Roles =
	[
		new("rol_admin", "Admin"),
		new("rol_editor", "Editor"),
		new("rol_viewer", "Viewer"),
	];

	// Each instance seeds its own Tenant, so one preview host's changes never show in another.
	private readonly InMemoryTenant _tenant = Seed();

	public Task<Result<IReadOnlyList<UserSummary>>> ListUsersAsync(CancellationToken cancellationToken)
	{
		return _tenant.ListUsersAsync(cancellationToken);
	}

	public Task<Result<IReadOnlyList<RoleSummary>>> ListRolesAsync(CancellationToken cancellationToken)
	{
		return _tenant.ListRolesAsync(cancellationToken);
	}

	public Task<Result<IReadOnlyList<UserSummary>>> ListRoleMembersAsync(string roleId,
		CancellationToken cancellationToken)
	{
		return _tenant.ListRoleMembersAsync(roleId, cancellationToken);
	}

	public Task<Result<IReadOnlyList<RoleSummary>>> ListUserRolesAsync(string userId, CancellationToken cancellationToken)
	{
		return _tenant.ListUserRolesAsync(userId, cancellationToken);
	}

	public Task<Result> AssignRoleAsync(string userId, string roleId, CancellationToken cancellationToken)
	{
		return ChangeAsync(userId, roleId, () => _tenant.AssignRoleAsync(userId, roleId, cancellationToken));
	}

	public Task<Result> RemoveRoleAsync(string userId, string roleId, CancellationToken cancellationToken)
	{
		return ChangeAsync(userId, roleId, () => _tenant.RemoveRoleAsync(userId, roleId, cancellationToken));
	}

	public Task<Result<RoleSummary>> CreateRoleAsync(string name, string? description,
		CancellationToken cancellationToken)
	{
		return _tenant.CreateRoleAsync(name, description, cancellationToken);
	}

	public Task<Result<ProfileFields>> GetProfileFieldsAsync(string userId, CancellationToken cancellationToken)
	{
		return _tenant.GetProfileFieldsAsync(userId, cancellationToken);
	}

	public Task<Result> UpdateProfileFieldsAsync(string userId, ProfileFields fields,
		CancellationToken cancellationToken)
	{
		return _tenant.UpdateProfileFieldsAsync(userId, fields, cancellationToken);
	}

	private static InMemoryTenant Seed()
	{
		InMemoryTenant tenant = new();
		foreach (UserSummary user in Users)
		{
			tenant.AddUser(user);
		}

		foreach (RoleSummary role in Roles)
		{
			tenant.AddRole(role);
		}

		foreach ((string roleId, UserSummary[] members) in InitialMembers)
		{
			foreach (UserSummary member in members)
			{
				tenant.AddMember(roleId, member.Id);
			}
		}

		return tenant;
	}

	// The Tenant answers an unknown Role or User as Auth0 does, so the page's failure alert can be previewed too. The
	// change-fails User exists, so only an unknown Role comes before their rate limit, as it would in Auth0.
	private async Task<Result> ChangeAsync(string userId, string roleId, Func<Task<Result>> change)
	{
		if (string.Equals(userId, ChangeFailsUserId, StringComparison.Ordinal) &&
			_tenant.Roles.Any(role => string.Equals(role.Id, roleId, StringComparison.Ordinal)))
		{
			return Result.Fail(ManagementApiErrors.RateLimited, ManagementApiErrors.RateLimitedMessage);
		}

		Result result = await change().ConfigureAwait(false);
		if (result.Success && string.Equals(userId, ReloadFailsUserId, StringComparison.Ordinal))
		{
			_tenant.FailOnce(ManagementApiCall.ListUsers, ManagementApiErrors.Unavailable);
		}

		return result;
	}
}
