// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     TriageLabelsDocTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  Architecture.Tests
// =============================================

namespace Architecture.Tests;

// docs/agents/triage-labels.md tells a session what each label means, so it must match factory/triage.md.
public class TriageLabelsDocTests
{
	private const string ManualRunLabel = "`manual-run`";

	private const string ManualRunMeaning = "A person chose to write it by hand, with `/workshop manual <n>`";

	[Fact]
	public void ManualRunRow_Meaning_SaysAPersonChoseToWriteIt()
	{
		// Arrange
		string[] lines = File.ReadAllLines(
			Path.Combine(RepositoryRoot.Find(), "docs", "agents", "triage-labels.md"));

		// Act
		string[][] rows = lines
			.Select(line => line.Trim())
			.Where(line => line.Length > 0 && line[0] == '|')
			.Select(line => line.Split('|'))
			.Where(cells => cells.Length > 3 && cells[2].Trim() == ManualRunLabel)
			.ToArray();

		// Assert
		rows.Should().ContainSingle("the doc's label table has exactly one {0} row", ManualRunLabel);
		rows[0][3].Trim().Should().Be(ManualRunMeaning);
	}
}
