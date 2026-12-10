// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ChangeRoleCommandValidatorTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using FluentValidation.Results;

using UI.Components.Features.Users;

namespace UI.Tests.Unit.Components.Features.Users;

public class ChangeRoleCommandValidatorTests
{
	private readonly ChangeRoleCommandValidator _sut = new();

	[Theory]
	[InlineData(RoleChange.Assign, "", "rol_admin", "User.IdRequired")]
	[InlineData(RoleChange.Assign, "   ", "rol_admin", "User.IdRequired")]
	[InlineData(RoleChange.Assign, "auth0|ada", "", "Role.IdRequired")]
	[InlineData(RoleChange.Assign, "auth0|ada", "   ", "Role.IdRequired")]
	[InlineData(RoleChange.Remove, "", "rol_admin", "User.IdRequired")]
	[InlineData(RoleChange.Remove, "   ", "rol_admin", "User.IdRequired")]
	[InlineData(RoleChange.Remove, "auth0|ada", "", "Role.IdRequired")]
	[InlineData(RoleChange.Remove, "auth0|ada", "   ", "Role.IdRequired")]
	public void Validate_BlankUserIdOrRoleId_FailsWithThatFieldsCode(RoleChange change, string userId, string roleId,
		string expectedCode)
	{
		// Arrange
		ChangeRoleCommand command = new(userId, roleId, change);

		// Act
		ValidationResult result = _sut.Validate(command);

		// Assert
		result.IsValid.Should().BeFalse();
		result.Errors.Should().ContainSingle()
			.Which.Should().Match<ValidationFailure>(failure =>
				failure.ErrorCode == expectedCode && !string.IsNullOrWhiteSpace(failure.ErrorMessage));
	}
}
