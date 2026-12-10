// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ChangeRoleCommand.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

namespace UI.Components.Features.Users;

/// <summary>
///   Asks to assign a Role to a User or to remove it from them.
/// </summary>
/// <param name="UserId">The User's Auth0 identifier, such as <c>auth0|123</c>.</param>
/// <param name="RoleId">The Role's Auth0 identifier, such as <c>rol_123</c>.</param>
/// <param name="Change">Whether the Role is assigned or removed.</param>
public sealed record ChangeRoleCommand(string UserId, string RoleId, RoleChange Change);
