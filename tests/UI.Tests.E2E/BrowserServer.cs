// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     BrowserServer.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.E2E
// =============================================

using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace UI.Tests.E2E;

/// <summary>
///   Runs Playwright's browser server in its pinned Docker image, so every machine renders pages with the same Chromium
///   and the same fonts, and a screenshot made on one matches the baseline made on another.
/// </summary>
internal sealed class BrowserServer : IAsyncDisposable
{
	// The image's browsers must match Microsoft.Playwright's version in Directory.Packages.props.
	private const string PlaywrightVersion = "1.65.2";
	private const string Image = $"mcr.microsoft.com/playwright:v{PlaywrightVersion}-noble";
	private static readonly TimeSpan s_startupTimeout = TimeSpan.FromMinutes(3);

	private readonly string _container;

	private BrowserServer(string container, int port)
	{
		_container = container;
		Endpoint = string.Create(CultureInfo.InvariantCulture, $"ws://127.0.0.1:{port}/");
	}

	/// <summary>The WebSocket address to connect Playwright to.</summary>
	public string Endpoint { get; }

	/// <summary>
	///   Starts the server and waits until it accepts connections. It shares the host's network, so the browser reaches
	///   the app at the address the AppHost gives it.
	/// </summary>
	public static async Task<BrowserServer> StartAsync(CancellationToken cancellationToken)
	{
		int port = FreePort();
		string container = string.Create(
			CultureInfo.InvariantCulture, $"auth0-management-e2e-{Environment.ProcessId}-{port}");
		// The server is the Playwright driver Microsoft.Playwright copies beside the tests, mounted read-only, so the
		// container downloads nothing and the server's version always matches the client's.
		string driver = Path.Combine(AppContext.BaseDirectory, ".playwright", "package");
		(int exitCode, string error) = await DockerAsync(
			[
				"run", "--detach", "--rm", "--init", "--ipc=host", "--network=host", "--name", container,
				"--user", "pwuser", "--volume", $"{driver}:/playwright:ro", Image,
				"node", "/playwright/cli.js", "run-server", "--port", port.ToString(CultureInfo.InvariantCulture),
				"--host", "127.0.0.1",
			],
			cancellationToken).ConfigureAwait(false);
		if (exitCode != 0)
		{
			throw new InvalidOperationException(
				$"Couldn't start the browser server in Docker (is Docker running?): {error.Trim()}");
		}

		BrowserServer server = new(container, port);
		await server.WaitUntilListeningAsync(port, cancellationToken).ConfigureAwait(false);
		return server;
	}

	/// <summary>Stops and removes the container.</summary>
	public async ValueTask DisposeAsync()
	{
		await DockerAsync(["stop", "--time", "2", _container], CancellationToken.None).ConfigureAwait(false);
	}

	private async Task WaitUntilListeningAsync(int port, CancellationToken cancellationToken)
	{
		using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		timeout.CancelAfter(s_startupTimeout);
		while (true)
		{
			try
			{
				using TcpClient client = new();
				await client.ConnectAsync(IPAddress.Loopback, port, timeout.Token).ConfigureAwait(false);
				return;
			}
			catch (SocketException)
			{
				await Task.Delay(TimeSpan.FromMilliseconds(500), timeout.Token).ConfigureAwait(false);
			}
			catch (OperationCanceledException) when (timeout.IsCancellationRequested)
			{
				(_, string logs) = await DockerAsync(["logs", _container], CancellationToken.None).ConfigureAwait(false);
				throw new TimeoutException($"The browser server didn't start within {s_startupTimeout}: {logs.Trim()}");
			}
		}
	}

	private static int FreePort()
	{
		using TcpListener listener = new(IPAddress.Loopback, 0);
		listener.Start();
		return ((IPEndPoint)listener.LocalEndpoint).Port;
	}

	// Returns the exit code and standard error (with standard output appended, for `docker logs`).
	private static async Task<(int ExitCode, string Error)> DockerAsync(
		IReadOnlyList<string> args, CancellationToken cancellationToken)
	{
		ProcessStartInfo start = new("docker")
		{
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false,
		};
		foreach (string arg in args)
		{
			start.ArgumentList.Add(arg);
		}

		using Process process = Process.Start(start)
			?? throw new InvalidOperationException("Couldn't run docker; is it installed and on PATH?");
		Task<string> output = process.StandardOutput.ReadToEndAsync(cancellationToken);
		Task<string> error = process.StandardError.ReadToEndAsync(cancellationToken);
		await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
		return (process.ExitCode, (await error.ConfigureAwait(false)) + (await output.ConfigureAwait(false)));
	}
}
