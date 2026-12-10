// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ResultTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  Domain.Tests.Unit
// =============================================

using Domain.Abstractions;

namespace Domain.Tests.Unit.Abstractions;

public class ResultTests
{
	[Fact]
	public void Ok_NoValue_SucceedsWithNoError()
	{
		// Arrange

		// Act
		Result result = Result.Ok();

		// Assert
		result.Success.Should().BeTrue();
		result.Failure.Should().BeFalse();
		result.Error.Should().BeNull();
	}

	[Fact]
	public void Fail_CodeAndMessage_FailsWithThatError()
	{
		// Arrange

		// Act
		Result result = Result.Fail("User.NotFound", "No User has that id.");

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError("User.NotFound", "No User has that id."));
	}

	[Fact]
	public void OkOfT_Value_SucceedsWithTheValue()
	{
		// Arrange

		// Act
		Result<int> result = Result.Ok(42);

		// Assert
		result.Success.Should().BeTrue();
		result.Value.Should().Be(42);
	}

	[Fact]
	public void FailOfT_CodeAndMessage_FailsWithNoValue()
	{
		// Arrange

		// Act
		Result<string> result = Result.Fail<string>("Role.AlreadyExists", "A Role with that name exists.");

		// Assert
		result.Failure.Should().BeTrue();
		result.Value.Should().BeNull();
		result.Error.Should().Be(new ResultError("Role.AlreadyExists", "A Role with that name exists."));
	}

	[Theory]
	[InlineData("", "A message.")]
	[InlineData(" ", "A message.")]
	[InlineData("User.NotFound", "")]
	public void Fail_BlankCodeOrMessage_Throws(string code, string message)
	{
		// Arrange

		// Act
		Action act = () => Result.Fail(code, message);

		// Assert
		act.Should().Throw<ArgumentException>();
	}
}
