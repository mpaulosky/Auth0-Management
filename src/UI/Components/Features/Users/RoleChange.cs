// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     RoleChange.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

namespace UI.Components.Features.Users;

/// <summary>
///   Whether a <see cref="ChangeRoleCommand" /> assigns a Role to a User or removes it from them.
/// </summary>
public enum RoleChange
{
	/// <summary>Assigns the Role to the User.</summary>
	Assign,

	/// <summary>
	///   Removes the Role from the User, guarded so the Tenant keeps an Admin.
	/// </summary>
	Remove,
}
