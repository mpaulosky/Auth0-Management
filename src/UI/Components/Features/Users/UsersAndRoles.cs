// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersAndRoles.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

namespace UI.Components.Features.Users;

/// <summary>
///   What the Users page shows: every User with their Role names, and every Role of the Tenant, so the page can offer
///   a Role no one holds yet.
/// </summary>
/// <param name="Users">Every User, in the order the Management API returns them.</param>
/// <param name="Roles">Every Role of the Tenant, sorted by name (ordinal).</param>
public sealed record UsersAndRoles(IReadOnlyList<UserWithRoles> Users, IReadOnlyList<RoleSummary> Roles);
