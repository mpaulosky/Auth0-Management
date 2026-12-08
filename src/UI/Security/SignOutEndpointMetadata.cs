// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     SignOutEndpointMetadata.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

namespace UI.Security;

/// <summary>
///   Endpoint metadata that marks an endpoint which ends the caller's session. Request-time session checks leave the
///   principal of a request to it alone, so the endpoint still sees who is signing out and can end every session they
///   hold, rather than finding an already-anonymous caller.
/// </summary>
public sealed class SignOutEndpointMetadata;
