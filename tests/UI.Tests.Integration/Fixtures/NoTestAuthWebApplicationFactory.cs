// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     NoTestAuthWebApplicationFactory.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

namespace UI.Tests.Integration.Fixtures;

/// <summary>
///   A <see cref="UiWebApplicationFactory" /> that leaves out <see cref="TestAuthHandler" />, so the app runs with only
///   its own authentication registrations (the same placeholder Auth0 settings and static OpenID Connect
///   configuration). Tests use it to prove nothing in the app signs a caller in from <see cref="TestAuthHandler" />'s
///   request headers.
/// </summary>
public sealed class NoTestAuthWebApplicationFactory : UiWebApplicationFactory
{
	/// <inheritdoc />
	protected override bool UsesTestAuthHandler => false;
}
