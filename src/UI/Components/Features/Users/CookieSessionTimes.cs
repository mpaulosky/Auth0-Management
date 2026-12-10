// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     CookieSessionTimes.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

namespace UI.Components.Features.Users;

/// <summary>
///   A cookie session's times that <see cref="AdminAccess.CheckSessionAsync" /> decides by; a circuit has none.
/// </summary>
/// <param name="SignedInAt">
///   When the session signed in, or <see langword="null" /> when it isn't known, which counts as before any removal.
/// </param>
/// <param name="LastCheck">
///   When the session was last checked, or <see langword="null" /> when it never was, so its check is due.
/// </param>
public sealed record CookieSessionTimes(DateTimeOffset? SignedInAt, DateTimeOffset? LastCheck);
