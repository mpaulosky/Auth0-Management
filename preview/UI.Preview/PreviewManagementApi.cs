using Domain.Abstractions;

using UI.Components.Features.Users;

namespace UI.Preview;

// Made-up Users and Roles, chosen to show the awkward cases: a long email, no name, no email and no Roles. Each
// instance keeps its own copy of the Role memberships, so assigning and removing Roles shows on the next load without
// leaking into another preview host. A successful Role change to the reload-fails User (ReloadFailsUserId) makes the
// next Users load fail once as unreachable, so the page's "the list couldn't be refreshed" alert can be previewed too;
// the load after that succeeds and shows the change. A Role change to the change-fails User (ChangeFailsUserId) is
// refused as rate limited, so the page's failed-change alert can be previewed too.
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

	// Guarded by _lock: circuits call the singleton from several threads.
	private readonly Dictionary<string, List<UserSummary>> _members =
		InitialMembers.ToDictionary(pair => pair.Key, pair => pair.Value.ToList(), StringComparer.Ordinal);

	private readonly Lock _lock = new();

	// Guarded by _lock: armed by a successful Role change to the reload-fails User, spent by the next Users load.
	private bool _failNextUsersLoad;

	public Task<Result<IReadOnlyList<UserSummary>>> ListUsersAsync(CancellationToken cancellationToken)
	{
		lock (_lock)
		{
			if (_failNextUsersLoad)
			{
				_failNextUsersLoad = false;

				return Task.FromResult(Result.Fail<IReadOnlyList<UserSummary>>(ManagementApiErrors.Unavailable,
					ManagementApiErrors.UnavailableMessage));
			}
		}

		return Task.FromResult(Result.Ok<IReadOnlyList<UserSummary>>(Users));
	}

	public Task<Result<IReadOnlyList<RoleSummary>>> ListRolesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(Result.Ok<IReadOnlyList<RoleSummary>>(Roles));
	}

	public Task<Result<IReadOnlyList<UserSummary>>> ListRoleMembersAsync(string roleId, CancellationToken cancellationToken)
	{
		lock (_lock)
		{
			return Task.FromResult(Result.Ok<IReadOnlyList<UserSummary>>([.. _members.GetValueOrDefault(roleId) ?? []]));
		}
	}

	public Task<Result<IReadOnlyList<RoleSummary>>> ListUserRolesAsync(string userId, CancellationToken cancellationToken)
	{
		lock (_lock)
		{
			RoleSummary[] roles = [.. Roles.Where(role => (_members.GetValueOrDefault(role.Id) ?? [])
				.Any(member => string.Equals(member.Id, userId, StringComparison.Ordinal)))];

			return Task.FromResult(Result.Ok<IReadOnlyList<RoleSummary>>(roles));
		}
	}

	public Task<Result> AssignRoleAsync(string userId, string roleId, CancellationToken cancellationToken)
	{
		return Task.FromResult(Change(userId, roleId, (members, user) =>
		{
			if (!members.Any(member => string.Equals(member.Id, user.Id, StringComparison.Ordinal)))
			{
				members.Add(user);
			}
		}));
	}

	public Task<Result> RemoveRoleAsync(string userId, string roleId, CancellationToken cancellationToken)
	{
		return Task.FromResult(Change(userId, roleId,
			(members, user) => members.RemoveAll(member => string.Equals(member.Id, user.Id, StringComparison.Ordinal))));
	}

	// Answers as Auth0 does for an unknown Role or User, so the page's failure alert can be previewed too.
	private Result Change(string userId, string roleId, Action<List<UserSummary>, UserSummary> change)
	{
		UserSummary? user = Users.FirstOrDefault(candidate => string.Equals(candidate.Id, userId, StringComparison.Ordinal));
		if (!Roles.Any(role => string.Equals(role.Id, roleId, StringComparison.Ordinal)))
		{
			return Result.Fail(ManagementApiErrors.RoleNotFound, ManagementApiErrors.RoleNotFoundMessage);
		}

		if (user is null)
		{
			return Result.Fail(ManagementApiErrors.UserNotFound, ManagementApiErrors.UserNotFoundMessage);
		}

		if (string.Equals(user.Id, ChangeFailsUserId, StringComparison.Ordinal))
		{
			return Result.Fail(ManagementApiErrors.RateLimited, ManagementApiErrors.RateLimitedMessage);
		}

		lock (_lock)
		{
			if (!_members.TryGetValue(roleId, out List<UserSummary>? members))
			{
				members = [];
				_members[roleId] = members;
			}

			change(members, user);
			_failNextUsersLoad |= string.Equals(user.Id, ReloadFailsUserId, StringComparison.Ordinal);
		}

		return Result.Ok();
	}
}
