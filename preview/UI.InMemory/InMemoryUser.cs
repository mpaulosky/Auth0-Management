// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     InMemoryUser.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.InMemory
// =============================================

namespace UI.InMemory;

/// <summary>
///   Who a made-up sign-in says is signed in.
/// </summary>
/// <param name="Id">Their Auth0 user ID, the <c>NameIdentifier</c> claim.</param>
/// <param name="Name">Their name, the OIDC <c>name</c> claim.</param>
/// <param name="RoleClaimType">The claim type their role claims come under, as Auth0's Post-Login Action adds them.</param>
/// <param name="RoleClaims">Each role claim's value, verbatim; an empty one is left out.</param>
public sealed record InMemoryUser(string Id, string Name, string RoleClaimType, IReadOnlyList<string> RoleClaims);
