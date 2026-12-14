// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     CreateRoleCommand.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

namespace UI.Components.Features.Users;

/// <summary>
///   Asks to create a Role in the Tenant.
/// </summary>
/// <param name="Name">The Role's name, as typed; it's created without surrounding whitespace.</param>
/// <param name="Description">What the Role is for, or <see langword="null" /> or blank for none.</param>
public sealed record CreateRoleCommand(string Name, string? Description);
