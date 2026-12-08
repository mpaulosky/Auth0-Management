using Domain.Abstractions;

using UI.Components.Features.Users;

namespace UI.Preview;

// Made-up Users and Roles, chosen to show the awkward cases: a long email, no name, no email and no Roles.
#pragma warning disable CA1812 // Created by dependency injection.
internal sealed class PreviewManagementApi : IManagementApi
#pragma warning restore CA1812
{
	public const string AdminId = "auth0|preview-admin";
	public const string AdminName = "Preview Admin";

	private static readonly UserSummary[] Users =
	[
		new(AdminId, AdminName, "admin@tenant.example"),
		new("auth0|ada", "Ada Lovelace", "ada@tenant.example"),
		new("auth0|long", "Bartholomew Featherstonehaugh-Worthington the Third",
			"bartholomew.featherstonehaugh-worthington@a-rather-long-subdomain.tenant.example"),
		new("auth0|noname", null, "no-name@tenant.example"),
		new("auth0|noemail", "Grace Hopper", null),
		new("auth0|noroles", "Alan Turing", "alan@tenant.example"),
	];

	private static readonly Dictionary<string, UserSummary[]> Members = new(StringComparer.Ordinal)
	{
		["rol_admin"] = [Users[0], Users[1]],
		["rol_editor"] = [Users[1], Users[2], Users[4]],
		["rol_viewer"] = [Users[1], Users[2], Users[3]],
	};

	private static readonly RoleSummary[] Roles =
	[
		new("rol_admin", "Admin"),
		new("rol_editor", "Editor"),
		new("rol_viewer", "Viewer"),
	];

	public Task<Result<IReadOnlyList<UserSummary>>> ListUsersAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(Result.Ok<IReadOnlyList<UserSummary>>(Users));
	}

	public Task<Result<IReadOnlyList<RoleSummary>>> ListRolesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(Result.Ok<IReadOnlyList<RoleSummary>>(Roles));
	}

	public Task<Result<IReadOnlyList<UserSummary>>> ListRoleMembersAsync(string roleId, CancellationToken cancellationToken)
	{
		return Task.FromResult(Result.Ok<IReadOnlyList<UserSummary>>(Members.GetValueOrDefault(roleId) ?? []));
	}

	public Task<Result<IReadOnlyList<RoleSummary>>> ListUserRolesAsync(string userId, CancellationToken cancellationToken)
	{
		RoleSummary[] roles = [.. Roles.Where(role => (Members.GetValueOrDefault(role.Id) ?? [])
			.Any(member => string.Equals(member.Id, userId, StringComparison.Ordinal)))];

		return Task.FromResult(Result.Ok<IReadOnlyList<RoleSummary>>(roles));
	}
}
