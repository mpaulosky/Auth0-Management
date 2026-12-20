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

	private const string ProtectedPathsBullet =
		"- An issue that changes protected paths (`protectedPaths` in `factory/config.json`) names each one as an exact "
		+ "file, marked as protected, and is labelled `workshop` like any other when its author has write access. The "
		+ "builder changes them, and the Gate holds the push until a person gives a go-ahead. `manual-run`, without "
		+ "`workshop` and worked with `/workshop manual <n>`, is for work a person wants to write by hand; no path "
		+ "requires it.";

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

	// factory/triage.md is the source: protected-path work is queued as `workshop`, and the Gate holds its push.
	[Fact]
	public void GitWorkflow_ProtectedPathsBullet_MatchesTriage()
	{
		// Arrange
		string[] lines = ReadLines();

		// Act
		int start = Array.FindIndex(
			lines,
			line => line.StartsWith("- An issue that changes protected paths", StringComparison.Ordinal));
		string? bullet = start < 0
			? null
			: string.Join(
				' ',
				lines
					.Skip(start + 1)
					.TakeWhile(line => line.StartsWith("  ", StringComparison.Ordinal))
					.Select(line => line.Trim())
					.Prepend(lines[start].Trim()));
		string[] oldBullets =
		[
			.. lines.Where(line =>
				line.StartsWith("- A person makes changes to protected paths", StringComparison.Ordinal)),
		];

		// Assert
		bullet.Should().Be(ProtectedPathsBullet);
		oldBullets.Should().BeEmpty("protected-path work is no longer split into a `manual-run` issue");
	}

	private static string[] ReadLines() =>
		File.ReadAllLines(Path.Combine(RepositoryRoot.Find(), "CLAUDE.md"));
}
