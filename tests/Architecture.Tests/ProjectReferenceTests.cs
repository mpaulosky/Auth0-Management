// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ProjectReferenceTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  Architecture.Tests
// =============================================

using System.Xml.Linq;

namespace Architecture.Tests;

public class ProjectReferenceTests
{
	[Theory]
	[InlineData("Domain", new string[0])]
	[InlineData("ServiceDefaults", new string[0])]
	[InlineData("UI", new[] { "Domain", "ServiceDefaults" })]
	public void ProjectReferences_SourceProject_ReferenceOnlyTheAllowedProjects(string project, string[] allowed)
	{
		// Arrange
		string projectFile = Path.Combine(FindRepositoryRoot(), "src", project, $"{project}.csproj");

		// Act
		IEnumerable<string> references = XDocument.Load(projectFile)
			.Descendants("ProjectReference")
			.Select(reference => Path.GetFileNameWithoutExtension((string?)reference.Attribute("Include") ?? string.Empty));

		// Assert
		references.Should().BeSubsetOf(allowed, "dependencies between the app's projects point inward only");
	}

	private static string FindRepositoryRoot()
	{
		DirectoryInfo? directory = new(AppContext.BaseDirectory);
		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Auth0Management.slnx")))
		{
			directory = directory.Parent;
		}

		return directory?.FullName ?? throw new InvalidOperationException("Auth0Management.slnx wasn't found above the test's folder.");
	}
}
