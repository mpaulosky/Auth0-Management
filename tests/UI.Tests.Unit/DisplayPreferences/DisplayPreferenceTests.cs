// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     DisplayPreferenceTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using Microsoft.AspNetCore.Http;

using UI.DisplayPreferences;

namespace UI.Tests.Unit.DisplayPreferences;

public class DisplayPreferenceTests
{
	private static readonly DisplayPreference s_flavor = new("/flavor", "flavor", "flavor");

	[Fact]
	public void Read_RequestWithTheCookie_ReturnsItsValue()
	{
		// Arrange
		DefaultHttpContext context = new();
		context.Request.Headers.Cookie = "other=x; flavor=vanilla";

		// Act
		string? value = s_flavor.Read(context);

		// Assert
		value.Should().Be("vanilla");
	}

	[Fact]
	public void Read_RequestWithoutTheCookie_ReturnsNull()
	{
		// Arrange
		DefaultHttpContext context = new();
		context.Request.Headers.Cookie = "other=x";

		// Act
		string? value = s_flavor.Read(context);

		// Assert
		value.Should().BeNull();
	}

	[Fact]
	public void Read_NoHttpContext_ReturnsNull()
	{
		// Arrange

		// Act
		string? value = s_flavor.Read(null);

		// Assert
		value.Should().BeNull();
	}
}
