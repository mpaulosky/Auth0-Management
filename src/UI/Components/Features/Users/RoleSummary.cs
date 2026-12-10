// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     RoleSummary.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

namespace UI.Components.Features.Users;

/// <summary>
///   A Role of the Tenant as the Users slice lists it.
/// </summary>
/// <param name="Id">The Role's Auth0 identifier, such as <c>rol_123</c>.</param>
/// <param name="Name">The Role's name, such as <c>Admin</c>.</param>
public sealed record RoleSummary(string Id, string Name);
