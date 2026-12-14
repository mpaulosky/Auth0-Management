// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     RecordedCall.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.InMemory
// =============================================

using UI.Components.Features.Users;

namespace UI.InMemory;

/// <summary>
///   One call an <see cref="InMemoryTenant" /> received, with the arguments that name a User or a Role.
/// </summary>
/// <param name="Call">Which call it was.</param>
/// <param name="UserId">The User's identifier, for a call that takes one.</param>
/// <param name="RoleId">The Role's identifier, for a call that takes one.</param>
/// <param name="RoleName">The Role's name, for the call that creates one.</param>
/// <param name="Fields">The Profile Fields that were sent, for the call that updates them.</param>
public sealed record RecordedCall(
	ManagementApiCall Call, string? UserId = null, string? RoleId = null, string? RoleName = null,
	ProfileFields? Fields = null);
