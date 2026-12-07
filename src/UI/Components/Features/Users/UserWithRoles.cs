// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UserWithRoles.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

namespace UI.Components.Features.Users;

/// <summary>
///   One row of the Users page: a User of the Tenant and the names of the Roles they're a member of.
/// </summary>
/// <param name="Id">The User's Auth0 identifier, such as <c>auth0|123</c>.</param>
/// <param name="Name">The User's name, when Auth0 has one.</param>
/// <param name="Email">The User's email, when Auth0 has one.</param>
/// <param name="Roles">The names of the User's Roles, sorted by name (ordinal); empty when they have none.</param>
public sealed record UserWithRoles(string Id, string? Name, string? Email, IReadOnlyList<string> Roles);
