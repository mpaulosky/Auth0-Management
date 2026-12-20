// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     IssueTrackerDocTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  Architecture.Tests
// =============================================

namespace Architecture.Tests;

// docs/agents/issue-tracker.md tells a session how to file for the Workshop, so it must match factory/triage.md.
public class IssueTrackerDocTests
{
	private const string Heading = "## Filing issues for the Workshop";

	private const string FilingParagraph =
		"The Workshop's queue can pick up a labelled issue at any time. File an issue without labels, set its blockers, "
		+ "then add its label. An issue that changes protected paths (`protectedPaths` in `factory/config.json`) names "
		+ "each one as an exact file, marked as protected, and is labelled `workshop` like any other when its author has "
		+ "write access; the Gate holds the push until a person gives a go-ahead. `manual-run`, without `workshop`, is "
		+ "for work a person wants to write by hand. `factory/triage.md` has the full rules.";

	[Fact]
	public void FilingForTheWorkshop_Paragraph_SaysProtectedPathsQueue()
	{
		// Arrange
		string[] lines = File.ReadAllLines(
			Path.Combine(RepositoryRoot.Find(), "docs", "agents", "issue-tracker.md"));

		// Act
		int heading = Array.FindIndex(lines, line => line.Trim() == Heading);
		string? paragraph = heading < 0
			? null
			: string.Join(
				' ',
				lines
					.Skip(heading + 1)
					.SkipWhile(string.IsNullOrWhiteSpace)
					.TakeWhile(line => !string.IsNullOrWhiteSpace(line))
					.Select(line => line.Trim()));

		// Assert
		heading.Should().BeGreaterThanOrEqualTo(0, "the doc has a \"{0}\" section", Heading);
		paragraph.Should().Be(FilingParagraph);
	}
}
