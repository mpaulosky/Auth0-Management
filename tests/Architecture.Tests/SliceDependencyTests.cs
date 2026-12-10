// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     SliceDependencyTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  Architecture.Tests
// =============================================

namespace Architecture.Tests;

public class SliceDependencyTests
{
	[Theory]
	[InlineData("UI.Components.Features.Users", "UI.Components.Features.Authentication")]
	[InlineData("UI.Security", "UI.Components.Features")]
	[InlineData("UI.DisplayPreferences", "UI.Components.Features")]
	public void UiTypes_ForbiddenSliceDependency_HaveNoDependencyOnIt(string sourceNamespace, string forbiddenNamespace)
	{
		// Arrange
		Types uiTypes = Types.InAssembly(typeof(Program).Assembly);

		// Act
		NetArchTest.Rules.TestResult result = uiTypes
			.That()
			.ResideInNamespace(sourceNamespace)
			.ShouldNot()
			.HaveDependencyOn(forbiddenNamespace)
			.GetResult();

		// Assert
		result.FailingTypeNames.Should().BeNullOrEmpty(
			"slices don't reach into each other, and code shared between them depends on no slice; failing types: {0}",
			string.Join(", ", result.FailingTypeNames ?? []));
	}
}
