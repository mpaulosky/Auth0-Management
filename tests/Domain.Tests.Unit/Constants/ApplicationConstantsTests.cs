// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ApplicationConstantsTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  Domain.Tests.Unit
// =============================================

using Domain.Constants;

namespace Domain.Tests.Unit.Constants;

public class ApplicationConstantsTests
{
	[Theory]
	[InlineData(ApplicationConstants.AdminPolicy, "AdminOnly")]
	[InlineData(ApplicationConstants.AdminRole, "Admin")]
	[InlineData(ApplicationConstants.ThemeCookie, "theme")]
	[InlineData(ApplicationConstants.PaletteCookie, "palette")]
	public void Constant_SharedName_HasExactValue(string constant, string expected)
	{
		// Arrange

		// Act
		string actual = constant;

		// Assert
		actual.Should().Be(expected);
	}
}
