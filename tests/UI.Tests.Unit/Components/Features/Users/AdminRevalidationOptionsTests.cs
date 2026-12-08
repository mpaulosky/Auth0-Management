// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminRevalidationOptionsTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Unit
// =============================================

using UI.Components.Features.Users;

namespace UI.Tests.Unit.Components.Features.Users;

public class AdminRevalidationOptionsTests
{
	[Fact]
	public void Readme_AdminRevalidationInterval_DocumentsOptionalSettingWithDefaultAndRange()
	{
		// Arrange
		string readme = RepositoryFiles.ReadAllText("README.md");
		string rowStart = $"| `{AdminRevalidationOptions.SectionName}:Interval` |";
		string environmentVariable = $"`{AdminRevalidationOptions.SectionName}__Interval`";
		string defaultInterval = new AdminRevalidationOptions().Interval.ToString("c");
		int releasesStart = readme.IndexOf("<!-- RELEASES_START -->", StringComparison.Ordinal);

		// Act
		string[] lines = readme.Split('\n');
		string? row = lines.FirstOrDefault(line => line.StartsWith(rowStart, StringComparison.Ordinal));
		int rowIndex = readme.IndexOf(rowStart, StringComparison.Ordinal);

		// Assert
		row.Should().NotBeNull("README.md should document {0} in a settings table row", rowStart);
		releasesStart.Should().BeGreaterThan(-1);
		rowIndex.Should().BeLessThan(releasesStart, "the setting belongs outside the generated Releases table");
		row.Should().Contain(environmentVariable)
			.And.Contain("No")
			.And.Contain(defaultInterval)
			.And.Contain("00:01:00")
			.And.Contain("00:30:00");
	}
}
