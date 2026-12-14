// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     CreateRoleCommandValidatorTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using FluentValidation.Results;

using UI.Components.Features.Users;

namespace UI.Tests.Unit.Components.Features.Users;

public class CreateRoleCommandValidatorTests
{
	private readonly CreateRoleCommandValidator _sut = new();

	// The name, the description, and the code the validator refuses them with, or null when it accepts them.
	public static TheoryData<string, string?, string?> LengthCases => new()
	{
		{ new string('a', 50), null, null },
		{ "  " + new string('a', 50) + "  ", null, null },
		{ new string('a', 51), null, "Role.NameTooLong" },
		{ new string(' ', 60), null, "Role.NameRequired" },
		{ "Support", new string('d', 140), null },
		{ "Support", "  " + new string('d', 140) + "  ", null },
		{ "Support", new string('d', 141), "Role.DescriptionTooLong" },
		{ "Support", "   ", null },
	};

	[Theory]
	[MemberData(nameof(LengthCases))]
	public void Validate_NameAndDescriptionLengths_RefusesOnlyTrimmedValuesOverTheLimit(string name,
		string? description, string? expectedCode)
	{
		// Arrange
		CreateRoleCommand command = new(name, description);

		// Act
		ValidationResult result = _sut.Validate(command);

		// Assert
		if (expectedCode is null)
		{
			result.IsValid.Should().BeTrue();
		}
		else
		{
			result.Errors.Should().ContainSingle().Which.ErrorCode.Should().Be(expectedCode);
		}
	}
}
