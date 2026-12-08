// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AssignRoleCommandValidatorTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Unit
// =============================================

using FluentValidation.Results;

using UI.Components.Features.Users;

namespace UI.Tests.Unit.Components.Features.Users;

public class AssignRoleCommandValidatorTests
{
	private readonly AssignRoleCommandValidator _sut = new();

	[Theory]
	[InlineData("", "rol_admin", "User.IdRequired")]
	[InlineData("   ", "rol_admin", "User.IdRequired")]
	[InlineData("auth0|ada", "", "Role.IdRequired")]
	[InlineData("auth0|ada", "   ", "Role.IdRequired")]
	public void Validate_BlankUserIdOrRoleId_FailsWithThatFieldsCode(string userId, string roleId, string expectedCode)
	{
		// Arrange
		AssignRoleCommand command = new(userId, roleId);

		// Act
		ValidationResult result = _sut.Validate(command);

		// Assert
		result.IsValid.Should().BeFalse();
		result.Errors.Should().ContainSingle()
			.Which.Should().Match<ValidationFailure>(failure =>
				failure.ErrorCode == expectedCode && !string.IsNullOrWhiteSpace(failure.ErrorMessage));
	}
}
