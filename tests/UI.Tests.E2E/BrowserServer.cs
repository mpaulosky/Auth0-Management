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

	private readonly DockerSettings _settings;
	private readonly string _container;

	private BrowserServer(DockerSettings settings, string container, int port)
	{
		_settings = settings;
		_container = container;
		Endpoint = string.Create(CultureInfo.InvariantCulture, $"ws://127.0.0.1:{port}/");
	}

	/// <summary>The WebSocket address to connect Playwright to.</summary>
	public string Endpoint { get; }

	/// <summary>
	///   Starts the server and waits until it accepts connections. It shares the host's network, so the browser reaches
	///   the app at the address the AppHost gives it.
	/// </summary>
	public static Task<BrowserServer> StartAsync(CancellationToken cancellationToken)
	{
		return StartAsync(DockerSettings.Default, cancellationToken);
	}

	/// <summary>
	///   Starts the server with the given docker executable and step timeouts. The image is pulled as its own step, so a
	///   stuck download fails within <see cref="DockerSettings.PullTimeout" /> and says so, rather than running until the
	///   caller's token ends it.
	/// </summary>
	internal static async Task<BrowserServer> StartAsync(DockerSettings settings, CancellationToken cancellationToken)
	{
		int port = FreePort();
		string container = string.Create(
			CultureInfo.InvariantCulture, $"auth0-management-e2e-{Environment.ProcessId}-{port}");
		// A failed pull isn't fatal: a machine offline with the image already local can still run it. When it can't, the
		// run's failure carries the pull's error too, since that is usually the reason.
		(int pullExitCode, string pullError) = await DockerAsync(
			settings, ["pull", Image], settings.PullTimeout, cancellationToken).ConfigureAwait(false);
		// The server is the Playwright driver Microsoft.Playwright copies beside the tests, mounted read-only, so the
		// container downloads nothing and the server's version always matches the client's.
		string driver = Path.Combine(AppContext.BaseDirectory, ".playwright", "package");
		int exitCode;
		string error;
		try
		{
			(exitCode, error) = await DockerAsync(
				settings,
				[
					"run", "--detach", "--rm", "--init", "--ipc=host", "--network=host", "--name", container,
					"--user", "pwuser", "--volume", $"{driver}:/playwright:ro", Image,
					"node", "/playwright/cli.js", "run-server", "--port", port.ToString(CultureInfo.InvariantCulture),
					"--host", "127.0.0.1",
				],
				settings.RunTimeout,
				cancellationToken).ConfigureAwait(false);
		}
		catch (Exception ex) when (ex is TimeoutException or OperationCanceledException)
		{
			// The daemon may have started the container before docker was killed, and no server will stop it.
			await RemoveContainerAsync(settings, container).ConfigureAwait(false);
			throw;
		}

		if (exitCode != 0)
		{
			string pull = pullExitCode == 0 ? string.Empty : $" (docker pull failed too: {pullError.Trim()})";
			throw new InvalidOperationException(
				$"Couldn't start the browser server in Docker (is Docker running?): {error.Trim()}{pull}");
		}

		BrowserServer server = new(settings, container, port);
		await server.WaitUntilListeningAsync(port, cancellationToken).ConfigureAwait(false);
		return server;
	}

	/// <summary>Stops and removes the container.</summary>
	public async ValueTask DisposeAsync()
	{
		await DockerAsync(_settings, ["stop", "--time", "2", _container], timeout: null, CancellationToken.None)
			.ConfigureAwait(false);
	}

	// Removes a container a killed `docker run` may have left. It runs whatever cancelled the run, under the run's
	// timeout, and a removal that times out is left to the daemon: the run's own failure is the one to report.
	private static async Task RemoveContainerAsync(DockerSettings settings, string container)
	{
		try
		{
			await DockerAsync(settings, ["rm", "-f", container], settings.RunTimeout, CancellationToken.None)
				.ConfigureAwait(false);
		}
		catch (TimeoutException)
		{
		}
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
				(_, string logs) = await DockerAsync(
					_settings, ["logs", _container], timeout: null, CancellationToken.None).ConfigureAwait(false);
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

	// Returns the exit code and standard error (with standard output appended, for `docker logs`). A step that outlives
	// its timeout, or that the caller cancels, is killed with its children, so a hung pull leaves nothing running; a
	// timeout throws a TimeoutException naming the step and the image. The timeout covers reading the output too, so a
	// child that keeps docker's pipes open after docker exits can't hold the step past it.
	private static async Task<(int ExitCode, string Error)> DockerAsync(
		DockerSettings settings, IReadOnlyList<string> args, TimeSpan? timeout, CancellationToken cancellationToken)
	{
		ProcessStartInfo start = new(settings.Executable)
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
		// The reads are awaited under the step's limit below, rather than given its token, so a cancelled read and a
		// killed process end the same way.
		Task<string> output = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
		Task<string> error = process.StandardError.ReadToEndAsync(CancellationToken.None);
		using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		if (timeout is { } step)
		{
			limit.CancelAfter(step);
		}

		try
		{
			await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
			string[] streams = await Task.WhenAll(error, output).WaitAsync(limit.Token).ConfigureAwait(false);
			return (process.ExitCode, streams[0] + streams[1]);
		}
		catch (OperationCanceledException) when (limit.IsCancellationRequested)
		{
			process.Kill(entireProcessTree: true);
			await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
			cancellationToken.ThrowIfCancellationRequested();
			// Not the caller's token, so the timeout fired, and only a step given one has a timeout to fire.
			throw new TimeoutException(string.Create(
				CultureInfo.InvariantCulture,
				$"docker {args[0]} {Image} didn't finish within {(int)timeout!.Value.TotalSeconds} s"));
		}
	}
}
