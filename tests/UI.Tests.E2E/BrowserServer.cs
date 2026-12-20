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
using System.Text;

namespace UI.Tests.E2E;

/// <summary>
///   Runs Playwright's browser server in its pinned Docker image, so every machine renders pages with the same Chromium
///   and the same fonts, and a screenshot made on one matches the baseline made on another.
/// </summary>
internal sealed class BrowserServer : IAsyncDisposable
{
	// The image's browsers must match Microsoft.Playwright's version in Directory.Packages.props.
	private const string PlaywrightVersion = "1.66.0";
	private const string Image = $"mcr.microsoft.com/playwright:v{PlaywrightVersion}-noble";
	private static readonly TimeSpan s_startupTimeout = TimeSpan.FromMinutes(3);
	private static readonly TimeSpan s_drainTimeout = TimeSpan.FromSeconds(5);

	// Set in each docker step's environment, with a value of its own, so a killed step can find every process it started,
	// even one that outlived docker.
	private const string StepVariable = "AUTH0_MANAGEMENT_E2E_DOCKER_STEP";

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

	// Removes the container a `docker run` that timed out or was cancelled may have left. It runs under the run's
	// timeout, not the caller's token, and a removal that times out is ignored: the run's own failure is the one to
	// report.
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
	// child that keeps docker's pipes open after docker exits can't hold the step past it, and that child is killed too.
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

		string mark = $"{StepVariable}={Guid.NewGuid():N}";
		start.Environment[StepVariable] = mark[(StepVariable.Length + 1)..];

		using Process process = Process.Start(start)
			?? throw new InvalidOperationException("Couldn't run docker; is it installed and on PATH?");
		// The reads are awaited under the step's limit below, rather than given its token, so a cancelled read and a
		// killed process end the same way. They share one log of the last line, which a timeout reports.
		LastLine last = new();
		Task<string> output = last.ReadAsync(process.StandardOutput);
		Task<string> error = last.ReadAsync(process.StandardError);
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
			KillMarked(mark);
			await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
			// With every writer killed, the pipes close and the reads end; one that doesn't is left behind, not awaited.
			await Task.WhenAll((Task)error, output).WaitAsync(s_drainTimeout, CancellationToken.None)
				.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
			cancellationToken.ThrowIfCancellationRequested();
			// Not the caller's token, so the timeout fired, and only a step given one has a timeout to fire. What docker
			// last wrote tells a hang (no output, or a line that stopped changing) from a download that was still going.
			string said = last.Line is { } line ? $"its last output was: {line}" : "it wrote no output";
			throw new TimeoutException(string.Create(
				CultureInfo.InvariantCulture,
				$"docker {args[0]} {Image} didn't finish within {(int)timeout!.Value.TotalSeconds} s; {said}"));
		}
	}

	// Reads a step's output as it comes, keeping the last non-empty line written to either stream, even one not ended
	// yet, so a timeout can say where docker had got to.
	private sealed class LastLine
	{
		private readonly Lock _gate = new();
		private string? _line;

		// The last non-empty line written so far, trimmed, or null when nothing but blank lines has been written.
		public string? Line
		{
			get
			{
				lock (_gate)
				{
					return _line;
				}
			}
		}

		// Reads the stream to its end and returns all of it.
		public async Task<string> ReadAsync(StreamReader reader)
		{
			StringBuilder text = new();
			StringBuilder pending = new();
			char[] buffer = new char[4096];
			int read;
			while ((read = await reader.ReadAsync(buffer, CancellationToken.None).ConfigureAwait(false)) > 0)
			{
				text.Append(buffer, 0, read);
				string? latest = null;
				foreach (char c in buffer.AsSpan(0, read))
				{
					if (c is not ('\n' or '\r'))
					{
						pending.Append(c);
						continue;
					}

					string line = pending.ToString().Trim();
					latest = line.Length > 0 ? line : latest;
					pending.Clear();
				}

				// A line not ended yet is the latest, as docker's progress may be.
				string unfinished = pending.ToString().Trim();
				latest = unfinished.Length > 0 ? unfinished : latest;
				if (latest is not null)
				{
					lock (_gate)
					{
						_line = latest;
					}
				}
			}

			return text.ToString();
		}
	}

	// Kills every process whose environment holds the step's mark. Kill(entireProcessTree) finds children through
	// their parent, so it misses one whose docker has already exited, which the system has handed to another parent;
	// the mark is inherited, so it finds that one too. It reads /proc, so it works on Linux, where the E2E tests run;
	// elsewhere the tree kill is all there is.
	private static void KillMarked(string mark)
	{
		if (!Directory.Exists("/proc"))
		{
			return;
		}

		foreach (string dir in Directory.EnumerateDirectories("/proc"))
		{
			if (!int.TryParse(Path.GetFileName(dir), NumberStyles.None, CultureInfo.InvariantCulture, out int pid))
			{
				continue;
			}

			try
			{
				// The environment is NUL-separated NAME=value entries, as the process was started with.
				string environment = Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(dir, "environ")));
				if (environment.Split('\0').Contains(mark, StringComparer.Ordinal))
				{
					using Process process = Process.GetProcessById(pid);
					process.Kill(entireProcessTree: true);
				}
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
				or InvalidOperationException)
			{
				// It exited while we looked, or it isn't ours to read.
			}
		}
	}
}
