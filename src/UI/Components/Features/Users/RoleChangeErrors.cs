// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     RoleChangeErrors.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

namespace UI.Components.Features.Users;

/// <summary>
///   The stable codes, and their fixed messages, with which assigning or removing a Role fails before any write to the
///   Tenant. <see cref="AdminRequired" /> and <see cref="OwnAdminRemoval" /> can follow a Management API read.
/// </summary>
public static class RoleChangeErrors
{
	/// <summary>The Admin tried to remove their own Admin Role.</summary>
	public const string OwnAdminRemoval = "Role.OwnAdminRemoval";

	/// <summary>
	///   The caller isn't a signed-in Admin with a User identifier by their claims, or the Tenant no longer assigns them
	///   the Admin Role or no longer has them at all.
	/// </summary>
	public const string AdminRequired = "Admin.Required";

	/// <summary>The command has no User identifier.</summary>
	public const string UserIdRequired = "User.IdRequired";

	/// <summary>The command has no Role identifier.</summary>
	public const string RoleIdRequired = "Role.IdRequired";

	/// <summary>The message for <see cref="OwnAdminRemoval" />.</summary>
	public const string OwnAdminRemovalMessage = "You can't remove your own Admin Role, so the Tenant keeps an Admin.";

	/// <summary>The message for <see cref="AdminRequired" />.</summary>
	public const string AdminRequiredMessage = "Only an Admin can change Roles.";

	/// <summary>The message for <see cref="UserIdRequired" />.</summary>
	public const string UserIdRequiredMessage = "Choose the User whose Roles to change.";

	/// <summary>The message for <see cref="RoleIdRequired" />.</summary>
	public const string RoleIdRequiredMessage = "Choose the Role to assign or remove.";
}
