// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     SignOutEndpointMetadata.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

namespace UI.Security;

/// <summary>
///   Endpoint metadata that marks an endpoint which ends the caller's session. Request-time session checks leave the
///   principal of a request to it alone, so the endpoint still sees who is signing out and can end every session they
///   hold, rather than finding an already-anonymous caller. Because it skips the Admin check, put it only on endpoints
///   that just end the caller's sessions.
/// </summary>
public sealed class SignOutEndpointMetadata;
