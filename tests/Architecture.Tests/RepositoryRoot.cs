// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     RepositoryRoot.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  Architecture.Tests
// =============================================

namespace Architecture.Tests;

// The repository's root: the nearest folder above the test's output that holds the solution file.
internal static class RepositoryRoot
{
	public static string Find()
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
