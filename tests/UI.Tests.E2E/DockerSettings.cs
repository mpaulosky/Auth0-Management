// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     DockerSettings.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.E2E
// =============================================

namespace UI.Tests.E2E;

/// <summary>
///   The docker executable <see cref="BrowserServer" /> runs, and how long it gives each step before it kills it. Tests
///   point it at a stub, so the fixtures that run real Docker in the same process keep their PATH.
/// </summary>
/// <param name="Executable">The docker executable: a name on PATH or an absolute path.</param>
/// <param name="PullTimeout">How long <c>docker pull</c> may take: a fresh runner downloads the whole image.</param>
/// <param name="RunTimeout">How long <c>docker run</c> may take once the image is local.</param>
internal sealed record DockerSettings(string Executable, TimeSpan PullTimeout, TimeSpan RunTimeout)
{
	/// <summary>
	///   Real Docker on PATH, with a 5-minute pull, since a fresh CI runner can take more than 90 s to download the
	///   image, and a 30 s run.
	/// </summary>
	public static DockerSettings Default { get; } = new("docker", TimeSpan.FromMinutes(5), TimeSpan.FromSeconds(30));
}
