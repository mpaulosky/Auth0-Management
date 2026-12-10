// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminRevalidationOptionsTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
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
		string[] cells = row?.Split('|').Select(cell => cell.Trim()).ToArray() ?? [];

		// Assert
		row.Should().NotBeNull("README.md should document {0} in a settings table row", rowStart);
		releasesStart.Should().BeGreaterThan(-1);
		rowIndex.Should().BeLessThan(releasesStart, "the setting belongs outside the generated Releases table");
		// A row "| Setting | Environment variable | Required |" splits into an empty cell first, then the columns.
		cells.Should().HaveCountGreaterThan(3);
		cells[2].Should().Be(environmentVariable);
		cells[3].Should().StartWith("No");
		cells[3].Should().Contain(defaultInterval)
			.And.Contain("00:01:00")
			.And.Contain("00:30:00");
	}
}
