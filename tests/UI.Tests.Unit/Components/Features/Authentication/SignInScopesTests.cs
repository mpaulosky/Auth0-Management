// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     SignInScopesTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using UI.Components.Features.Authentication;

namespace UI.Tests.Unit.Components.Features.Authentication;

public class SignInScopesTests
{
	[Theory]
	[InlineData(null, "openid profile email")]
	[InlineData("", "openid profile email")]
	[InlineData("openid profile", "openid profile email")]
	[InlineData("openid  profile ", "openid profile email")]
	[InlineData("email", "email openid profile")]
	[InlineData("openid profile email", "openid profile email")]
	[InlineData("openid email profile email", "openid email profile")]
	[InlineData("offline_access email", "offline_access email openid profile")]
	[InlineData("openid profile email offline_access", "openid profile email offline_access")]
	public void With_Scope_KeepsItsScopesAndAddsOpenIdProfileAndEmailEachOnce(string? scope, string expected)
	{
		// Arrange

		// Act
		string result = SignInScopes.With(scope);

		// Assert
		result.Should().Be(expected);
	}
}
