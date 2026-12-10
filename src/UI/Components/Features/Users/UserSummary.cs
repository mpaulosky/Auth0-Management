// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UserSummary.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

namespace UI.Components.Features.Users;

/// <summary>
///   A User of the Tenant as the Users slice lists them.
/// </summary>
/// <param name="Id">The User's Auth0 identifier, such as <c>auth0|123</c>.</param>
/// <param name="Name">The User's name, when Auth0 has one.</param>
/// <param name="Email">The User's email, when Auth0 has one.</param>
public sealed record UserSummary(string Id, string? Name, string? Email);
