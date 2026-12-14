// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     IManagementApi.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using Domain.Abstractions;

namespace UI.Components.Features.Users;

/// <summary>
///   The boundary over Auth0's Management API, in the app's own types, so handlers can be tested against a substitute.
///   Each list reads every page the Management API returns. A failure comes back as a failed <see cref="Result" /> with
///   a code from <see cref="ManagementApiErrors" />.
/// </summary>
public interface IManagementApi
{
	/// <summary>
	///   Lists every User of the Tenant, up to Auth0's limit of 1,000: the Management API's Users list serves only its
	///   first 1,000 records, so a Tenant with more gets its first 1,000 Users and no failure.
	/// </summary>
	/// <param name="cancellationToken">Cancels the call.</param>
	/// <returns>Every User, at most 1,000, or a failure.</returns>
	Task<Result<IReadOnlyList<UserSummary>>> ListUsersAsync(CancellationToken cancellationToken);

	/// <summary>
	///   Lists every Role of the Tenant.
	/// </summary>
	/// <param name="cancellationToken">Cancels the call.</param>
	/// <returns>Every Role, or a failure.</returns>
	Task<Result<IReadOnlyList<RoleSummary>>> ListRolesAsync(CancellationToken cancellationToken);

	/// <summary>
	///   Lists every User a Role is assigned to.
	/// </summary>
	/// <param name="roleId">The Role's identifier.</param>
	/// <param name="cancellationToken">Cancels the call.</param>
	/// <returns>Every User holding the Role, or a failure, <see cref="ManagementApiErrors.RoleNotFound" /> when the Role
	///   doesn't exist.</returns>
	Task<Result<IReadOnlyList<UserSummary>>> ListRoleMembersAsync(string roleId, CancellationToken cancellationToken);

	/// <summary>
	///   Lists every Role assigned to the User directly.
	/// </summary>
	/// <param name="userId">The User's identifier.</param>
	/// <param name="cancellationToken">Cancels the call.</param>
	/// <returns>Every Role the User holds, or a failure, <see cref="ManagementApiErrors.UserNotFound" /> when the User
	///   doesn't exist.</returns>
	Task<Result<IReadOnlyList<RoleSummary>>> ListUserRolesAsync(string userId, CancellationToken cancellationToken);

	/// <summary>
	///   Assigns a Role to a User. Assigning a Role the User already holds succeeds and changes nothing.
	/// </summary>
	/// <param name="userId">The User's identifier.</param>
	/// <param name="roleId">The Role's identifier.</param>
	/// <param name="cancellationToken">Cancels the call.</param>
	/// <returns>Success, or a failure, <see cref="ManagementApiErrors.RoleNotFound" /> when the Role doesn't exist and
	///   <see cref="ManagementApiErrors.UserNotFound" /> when the User doesn't.</returns>
	Task<Result> AssignRoleAsync(string userId, string roleId, CancellationToken cancellationToken);

	/// <summary>
	///   Removes a Role from a User. Removing a Role the User doesn't hold succeeds and changes nothing.
	/// </summary>
	/// <param name="userId">The User's identifier.</param>
	/// <param name="roleId">The Role's identifier.</param>
	/// <param name="cancellationToken">Cancels the call.</param>
	/// <returns>Success, or a failure, <see cref="ManagementApiErrors.RoleNotFound" /> when the Role doesn't exist and
	///   <see cref="ManagementApiErrors.UserNotFound" /> when the User doesn't.</returns>
	Task<Result> RemoveRoleAsync(string userId, string roleId, CancellationToken cancellationToken);

	/// <summary>
	///   Creates a Role in the Tenant, held by no User yet.
	/// </summary>
	/// <param name="name">The Role's name, which isn't blank.</param>
	/// <param name="description">What the Role is for, or <see langword="null" /> for none.</param>
	/// <param name="cancellationToken">Cancels the call.</param>
	/// <returns>The Role as the Tenant created it, with its identifier, or a failure,
	///   <see cref="ManagementApiErrors.RoleAlreadyExists" /> when the Tenant already holds a Role with that
	///   name.</returns>
	Task<Result<RoleSummary>> CreateRoleAsync(string name, string? description, CancellationToken cancellationToken);

	/// <summary>
	///   Reads one User's Profile Fields.
	/// </summary>
	/// <param name="userId">The User's identifier.</param>
	/// <param name="cancellationToken">Cancels the call.</param>
	/// <returns>The User's six Profile Fields, <see langword="null" /> where they have none, or a failure,
	///   <see cref="ManagementApiErrors.UserNotFound" /> when the User doesn't exist.</returns>
	Task<Result<ProfileFields>> GetProfileFieldsAsync(string userId, CancellationToken cancellationToken);

	/// <summary>
	///   Changes a User's Profile Fields: each field of <paramref name="fields" /> that isn't <see langword="null" />.
	///   A <see langword="null" /> field isn't sent, so it keeps its value. Nothing else about the User can be changed
	///   through this boundary.
	/// </summary>
	/// <param name="userId">The User's identifier.</param>
	/// <param name="fields">The new values, <see langword="null" /> for each field to leave as it is.</param>
	/// <param name="cancellationToken">Cancels the call.</param>
	/// <returns>Success, or a failure, <see cref="ManagementApiErrors.UserNotFound" /> when the User doesn't exist and
	///   <see cref="ManagementApiErrors.FieldNotEditable" /> when Auth0 won't make the change.</returns>
	Task<Result> UpdateProfileFieldsAsync(string userId, ProfileFields fields, CancellationToken cancellationToken);
}
