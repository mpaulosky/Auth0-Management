// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     EditorConfigTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  Architecture.Tests
// =============================================

namespace Architecture.Tests;

public class EditorConfigTests
{
	// The build checks each file's header against its folder's template (IDE0073), but a folder with no template has
	// nothing to check against, so a new project would skip the header without this test.
	[Fact]
	public void FileHeaderTemplate_EachProjectFolder_HasASectionNamingItsProject()
	{
		// Arrange
		string root = FindRepositoryRoot();
		Dictionary<string, string> templates = FileHeaderTemplates(Path.Combine(root, ".editorconfig"));

		// Act
		string[] missing =
		[
			.. ProjectFolders(root)
				.Where(folder => !templates.TryGetValue(folder.Path, out string? template)
					|| template != ExpectedTemplate(folder.Path, folder.Project))
				.Select(folder => folder.Path),
		];

		// Assert
		missing.Should().BeEmpty("each project folder needs a [<folder>/**.cs] section with its own file header");
	}

	// The Workshop's engine is the same bytes in every repository that runs it, so its header names the Workshop, not
	// this solution.
	private static string ExpectedTemplate(string folder, string project) =>
		"=============================================\\n"
		+ "Copyright (c) 2026. All rights reserved.\\n"
		+ "File Name :     {fileName}\\n"
		+ "Company :       mpaulosky\\n"
		+ "Author :        mpaulosky\\n"
		+ (folder.StartsWith("factory/", StringComparison.Ordinal)
			? "Solution Name : Workshop\\n"
			: "Solution Name : Auth0Management\\n")
		+ $"Project Name :  {project}\\n"
		+ "=============================================";

	// Every folder holding a .csproj, relative to the root with '/' separators, skipping dot folders (worktrees, git)
	// and build output.
	private static IEnumerable<(string Path, string Project)> ProjectFolders(string root)
	{
		return Directory.EnumerateFiles(root, "*.csproj", SearchOption.AllDirectories)
			.Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))
			.Where(file => !file.Split('/').Any(part =>
				part.StartsWith('.', StringComparison.Ordinal) || part is "node_modules" or "bin" or "obj"))
			.Select(file => (Path: file[..file.LastIndexOf('/', StringComparison.Ordinal)],
				Project: Path.GetFileNameWithoutExtension(file)));
	}

	// Each "[<folder>/**.cs]" section's file_header_template, keyed by the folder.
	private static Dictionary<string, string> FileHeaderTemplates(string editorConfig)
	{
		Dictionary<string, string> templates = [];
		string? folder = null;
		foreach (string line in File.ReadLines(editorConfig).Select(line => line.Trim()))
		{
			if (line.StartsWith('[', StringComparison.Ordinal))
			{
				folder = line.EndsWith("/**.cs]", StringComparison.Ordinal) ? line[1..^"/**.cs]".Length] : null;
			}
			else if (folder is not null && line.StartsWith("file_header_template", StringComparison.Ordinal))
			{
				templates[folder] = line[(line.IndexOf('=', StringComparison.Ordinal) + 1)..].Trim();
			}
		}

		return templates;
	}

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
