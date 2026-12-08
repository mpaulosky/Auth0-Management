// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     RemoveRoleCommand.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

namespace UI.Components.Features.Users;

/// <summary>
///   Asks to remove a Role from a User.
/// </summary>
/// <param name="UserId">The User's Auth0 identifier, such as <c>auth0|123</c>.</param>
/// <param name="RoleId">The Role's Auth0 identifier, such as <c>rol_123</c>.</param>
public sealed record RemoveRoleCommand(string UserId, string RoleId);
