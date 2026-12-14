// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ManagementApiCall.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.InMemory
// =============================================

using UI.Components.Features.Users;

namespace UI.InMemory;

/// <summary>
///   The <see cref="IManagementApi" /> calls an <see cref="InMemoryTenant" /> answers, records and can be made to fail.
/// </summary>
public enum ManagementApiCall
{
	/// <summary><see cref="IManagementApi.ListUsersAsync" />.</summary>
	ListUsers,

	/// <summary><see cref="IManagementApi.ListRolesAsync" />.</summary>
	ListRoles,

	/// <summary><see cref="IManagementApi.ListRoleMembersAsync" />.</summary>
	ListRoleMembers,

	/// <summary><see cref="IManagementApi.ListUserRolesAsync" />.</summary>
	ListUserRoles,

	/// <summary><see cref="IManagementApi.AssignRoleAsync" />.</summary>
	AssignRole,

	/// <summary><see cref="IManagementApi.RemoveRoleAsync" />.</summary>
	RemoveRole,

	/// <summary><see cref="IManagementApi.CreateRoleAsync" />.</summary>
	CreateRole,

	/// <summary><see cref="IManagementApi.GetProfileFieldsAsync" />.</summary>
	GetProfileFields,

	/// <summary><see cref="IManagementApi.UpdateProfileFieldsAsync" />.</summary>
	UpdateProfileFields,
}
