using System.Runtime.CompilerServices;

namespace UI.Tests.E2E;

/// <summary>
///   Compares a screenshot with its baseline, <c>Snapshots/&lt;name&gt;.verified.png</c> beside the test's source. The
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
	/// <param name="sourcePath">The calling test's source file, filled in by the compiler.</param>
	public static async Task MatchAsync(
		byte[] png, string name, CancellationToken cancellationToken, [CallerFilePath] string sourcePath = "")
	{
		string folder = Path.Combine(Path.GetDirectoryName(sourcePath)!, "Snapshots");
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
}
