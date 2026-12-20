// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ClaudeMdTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  Architecture.Tests
// =============================================

namespace Architecture.Tests;

// The root CLAUDE.md loads in every session, so its commands and Git workflow must say what the Workshop does.
public class ClaudeMdTests
{
	private const string ScriptPrefix = "dotnet run --no-launch-profile factory/bin/";

	private const string PullRequestBullet =
		"- Pull requests target `main` and include tests for what they change. The maintainer merges the pull requests "
		+ "a person opens; a Workshop Job merges through `job.cs merge` once the approver approves it and its Merge Gate "
		+ "and its pull request's CI checks pass.";

	// A launch profile next to a script can set its environment, trusted lists included, so every script runs without.
	[Fact]
	public void Commands_FactoryScripts_RunWithNoLaunchProfile()
	{
		// Arrange
		string[] lines = ReadLines();

		// Act
		string[] scriptLines =
		[
			.. lines.Where(line => line.StartsWith("dotnet run", StringComparison.Ordinal)
				&& line.Contains("factory/bin/", StringComparison.Ordinal)),
		];
		string[] withoutFlag = [.. scriptLines.Where(line => !line.StartsWith(ScriptPrefix, StringComparison.Ordinal))];
		int withFlag = lines.Count(line => line.StartsWith(ScriptPrefix, StringComparison.Ordinal));

		// Assert
		withoutFlag.Should().BeEmpty("every factory/bin script runs as `{0}<script>.cs`", ScriptPrefix);
		withFlag.Should().Be(11, "the Commands block lists eleven factory/bin script lines");
	}

	[Fact]
	public void GitWorkflow_Heading_HasNoInterimNote()
	{
		// Arrange
		string[] lines = ReadLines();

		// Act
		string[] headings = [.. lines.Where(line => line.StartsWith("## Git workflow", StringComparison.Ordinal))];

		// Assert
		headings.Should().Equal(["## Git workflow"]);
	}

	// The maintainer merges a person's pull requests, but job.cs merge merges an approved Job's.
	[Fact]
	public void GitWorkflow_PullRequestBullet_SaysWhoMerges()
	{
		// Arrange
		string[] lines = ReadLines();

		// Act
		int start = Array.FindIndex(lines, line => line.StartsWith("- Pull requests target", StringComparison.Ordinal));
		string? bullet = start < 0
			? null
			: string.Join(
				' ',
				lines
					.Skip(start + 1)
					.TakeWhile(line => line.StartsWith("  ", StringComparison.Ordinal))
					.Select(line => line.Trim())
					.Prepend(lines[start].Trim()));

		// Assert
		bullet.Should().Be(PullRequestBullet);
	}

	private static string[] ReadLines() =>
		File.ReadAllLines(Path.Combine(RepositoryRoot.Find(), "CLAUDE.md"));
}
