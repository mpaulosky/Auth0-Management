// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     GetProfileFieldsQuery.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

namespace UI.Components.Features.Users;

/// <summary>
///   Asks for one User's Profile Fields.
/// </summary>
/// <param name="UserId">The identifier of the User.</param>
public sealed record GetProfileFieldsQuery(string UserId);
