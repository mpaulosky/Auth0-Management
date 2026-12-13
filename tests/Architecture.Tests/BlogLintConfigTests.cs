// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     BlogLintConfigTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  Architecture.Tests
// =============================================

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Architecture.Tests;

// The release workflow generates the posts in docs/blogs/, and the root .markdownlint-cli2.jsonc ignores that folder,
// but an editor's markdownlint lints them anyway. docs/blogs/.markdownlint.jsonc relaxes the rules they break there.
public partial class BlogLintConfigTests
{
	public static TheoryData<KeptRuleCase> KeptRuleCases => new()
	{
		new KeptRuleCase("MD010", "# Title\n\nA line with a\thard tab.\n"),
		new KeptRuleCase("MD012", "# Title\n\nOne paragraph.\n\n\nAnother paragraph.\n"),
		new KeptRuleCase("MD047", "# Title\n\nNo newline at the end."),
	};

	[Fact]
	public async Task MarkdownLint_GeneratedBlogPosts_ReportsNoIssues()
	{
		// Arrange
		string root = FindRepositoryRoot();
		string blogs = Path.Combine(root, "docs", "blogs");
		int posts = Directory.GetFiles(blogs, "*.md").Length;

		// Act
		(int exitCode, string output) = await RunMarkdownLintAsync(root, blogs, "*.md");

		// Assert
		exitCode.Should().Be(0, "markdownlint should report no issues in docs/blogs, but said:\n{0}", output);
		Match linting = LintingLine().Match(output);
		linting.Success.Should().BeTrue("markdownlint should report how many files it linted, but said:\n{0}", output);
		int.Parse(linting.Groups["count"].Value, System.Globalization.CultureInfo.InvariantCulture)
			.Should().Be(posts, "markdownlint should lint every post in docs/blogs, but said:\n{0}", output);
	}

	[Theory]
	[MemberData(nameof(KeptRuleCases))]
	public async Task MarkdownLint_BlogConfigWithAPostBreakingAKeptRule_ReportsTheRule(KeptRuleCase rule)
	{
		// Arrange
		ArgumentNullException.ThrowIfNull(rule);
		string root = FindRepositoryRoot();
		string folder = Directory.CreateTempSubdirectory("blog-lint-").FullName;
		try
		{
			File.Copy(Path.Combine(root, "docs", "blogs", ".markdownlint.jsonc"),
				Path.Combine(folder, ".markdownlint.jsonc"));
			await File.WriteAllTextAsync(Path.Combine(folder, "post.md"), rule.Document,
				TestContext.Current.CancellationToken);

			// Act
			(int exitCode, string output) = await RunMarkdownLintAsync(root, folder, "post.md");

			// Assert
			exitCode.Should().NotBe(0, "markdownlint should report {0}, but said:\n{1}", rule.RuleId, output);
			output.Should().Contain(rule.RuleId, "the post breaks {0}", rule.RuleId);
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}

	private static async Task<(int ExitCode, string Output)> RunMarkdownLintAsync(
		string root, string workingFolder, string argument)
	{
		string binary = Path.Combine(root, "node_modules", ".bin",
			OperatingSystem.IsWindows() ? "markdownlint-cli2.cmd" : "markdownlint-cli2");
		File.Exists(binary).Should().BeTrue("markdownlint-cli2 is missing from {0}; run `pnpm install`", binary);

		ProcessStartInfo start = new(binary, [argument])
		{
			WorkingDirectory = workingFolder,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false,
		};
		using Process process = Process.Start(start)
			?? throw new InvalidOperationException($"{binary} didn't start.");
		Task<string> standardOutput = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
		Task<string> standardError = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
		await process.WaitForExitAsync(TestContext.Current.CancellationToken);

		return (process.ExitCode, await standardOutput + await standardError);
	}

	// markdownlint-cli2 prints "Linting: 1 file" or "Linting: 170 files".
	[GeneratedRegex(@"Linting: (?<count>\d+) files?\b")]
	private static partial Regex LintingLine();

	private static string FindRepositoryRoot()
	{
		DirectoryInfo? directory = new(AppContext.BaseDirectory);
		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Auth0Management.slnx")))
		{
			directory = directory.Parent;
		}

		return directory?.FullName
			?? throw new InvalidOperationException("Auth0Management.slnx wasn't found above the test's folder.");
	}
}

// A rule the blog folder's config keeps, and a post that breaks only that rule.
[SuppressMessage(
	"Maintainability",
	"CA1515",
	Justification = "xUnit passes it to a public test method, so it must be public.")]
public sealed record KeptRuleCase(string RuleId, string Document)
{
	public override string ToString() => RuleId;
}
