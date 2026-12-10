// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ManagementApiErrorsTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using Domain.Abstractions;

using UI.Components.Features.Users;

namespace UI.Tests.Unit.Components.Features.Users;

public sealed class ManagementApiErrorsTests
{
	[Theory]
	[InlineData(ManagementApiErrors.RoleNotFound, ManagementApiErrors.RoleNotFoundMessage)]
	[InlineData(ManagementApiErrors.UserNotFound, ManagementApiErrors.UserNotFoundMessage)]
	[InlineData(ManagementApiErrors.RateLimited, ManagementApiErrors.RateLimitedMessage)]
	[InlineData(ManagementApiErrors.Forbidden, ManagementApiErrors.ForbiddenMessage)]
	[InlineData(ManagementApiErrors.Unavailable, ManagementApiErrors.UnavailableMessage)]
	public void For_CodeWithMessage_ReturnsTheCodeWithItsFixedMessage(string code, string message)
	{
		// Arrange
		ResultError expected = new(code, message);

		// Act
		ResultError error = ManagementApiErrors.For(code);

		// Assert
		error.Should().Be(expected);
	}

	[Fact]
	public void For_CodeWithoutMessage_ThrowsArgumentOutOfRangeException()
	{
		// Arrange
		const string code = "Tenant.Unknown";

		// Act
		Func<ResultError> errorFor = () => ManagementApiErrors.For(code);

		// Assert
		errorFor.Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("code");
	}
}
