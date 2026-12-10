// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ChangeRoleCommand.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using System.Security.Claims;

using Domain.Constants;

namespace UI.Components.Features.Users;

/// <summary>
///   Asks to assign a Role to a User or to remove it from them.
/// </summary>
/// <param name="UserId">The User's Auth0 identifier, such as <c>auth0|123</c>.</param>
/// <param name="RoleId">The Role's Auth0 identifier, such as <c>rol_123</c>.</param>
/// <param name="Change">Whether the Role is assigned or removed.</param>
public sealed record ChangeRoleCommand(string UserId, string RoleId, RoleChange Change)
{
	/// <summary>
	///   Whether this change would remove the Admin Role from the <paramref name="admin" /> making it, which no Admin may
	///   do. <see cref="ChangeRoleHandler" /> refuses it with <see cref="RoleChangeErrors.OwnAdminRemoval" />, and the
	///   Users page disables its button, so the two can't disagree.
	/// </summary>
	/// <param name="roleName">The name of the Role <see cref="RoleId" /> names, as the Tenant gives it.</param>
	/// <param name="admin">The signed-in Admin making the change.</param>
	/// <returns>
	///   <see langword="true" /> for a removal of the Role named exactly <see cref="ApplicationConstants.AdminRole" />
	///   from the User whose identifier is exactly the <paramref name="admin" />'s <see cref="ClaimTypes.NameIdentifier" />.
	/// </returns>
	public bool RemovesOwnAdminRole(string roleName, ClaimsPrincipal admin)
	{
		ArgumentNullException.ThrowIfNull(admin);

		// The id must be exactly as Auth0 returns it, as the Users list gives it, for this check to find a self-removal.
		return Change == RoleChange.Remove &&
			string.Equals(roleName, ApplicationConstants.AdminRole, StringComparison.Ordinal) &&
			string.Equals(UserId, admin.FindFirst(ClaimTypes.NameIdentifier)?.Value, StringComparison.Ordinal);
	}
}
