// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     Snapshot.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.E2E
// =============================================

namespace UI.Tests.E2E;

/// <summary>
///   Compares a screenshot with its baseline, <c>Snapshots/&lt;name&gt;.verified.png</c> in this project's folder. The
///   browser runs in Playwright's pinned Docker image, so the same page gives the same bytes on every machine.
/// </summary>
internal static class Snapshot
{
	/// <summary>
	///   Passes when <paramref name="png" /> equals the baseline. Otherwise writes it as
	///   <c>&lt;name&gt;.received.png</c> beside the baseline and fails. A person accepts a change by renaming that file
	///   over the baseline; the tests never accept one themselves, and the gate refuses a committed received file.
	/// </summary>
	/// <param name="png">The screenshot.</param>
	/// <param name="name">The snapshot's name, unique in the test's folder.</param>
	/// <param name="cancellationToken">Stops the file access.</param>
	public static async Task MatchAsync(byte[] png, string name, CancellationToken cancellationToken)
	{
		string folder = Path.Combine(ProjectFolder(), "Snapshots");
		string verified = Path.Combine(folder, $"{name}.verified.png");
		string received = Path.Combine(folder, $"{name}.received.png");
		byte[]? baseline = File.Exists(verified) ? await File.ReadAllBytesAsync(verified, cancellationToken) : null;
		if (baseline is not null && baseline.AsSpan().SequenceEqual(png))
		{
			File.Delete(received);
			return;
		}

		Directory.CreateDirectory(folder);
		await File.WriteAllBytesAsync(received, png, cancellationToken);
		string reason = baseline is null ? "has no baseline" : "differs from its baseline";
		throw new Xunit.Sdk.XunitException(
			$"Snapshot {name} {reason}. Compare {received} with {verified}, and rename it over the baseline only if the "
			+ "change is intended.");
	}

	// The project folder holds the .csproj above the test's bin folder. A CI build maps source paths to /_/ for
	// deterministic output, so [CallerFilePath] can't find it there.
	private static string ProjectFolder()
	{
		for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
		{
			if (File.Exists(Path.Combine(folder.FullName, "UI.Tests.E2E.csproj")))
			{
				return folder.FullName;
			}
		}

		throw new InvalidOperationException($"No UI.Tests.E2E.csproj above {AppContext.BaseDirectory}.");
	}
}
