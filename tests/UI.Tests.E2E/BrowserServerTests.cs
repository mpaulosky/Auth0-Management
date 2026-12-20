// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     BrowserServerTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.E2E
// =============================================

using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;

namespace UI.Tests.E2E;

// The docker stub is a shell script, so these tests run where the E2E tests do: Linux and macOS.
[UnsupportedOSPlatform("windows")]
public sealed class BrowserServerTests : IDisposable
{
	private const string Image = "mcr.microsoft.com/playwright:v1.66.0-noble";
	private static readonly TimeSpan s_short = TimeSpan.FromSeconds(1);
	private static readonly TimeSpan s_long = TimeSpan.FromMinutes(5);
	private static readonly TimeSpan s_deadline = TimeSpan.FromSeconds(10);

	private readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("browser-server-tests-");

	private enum Behavior
	{
		Succeed,
		Fail,
		Hang,
		HangAfterOutput,
		ExitLeavingChild,
	}

	private string ArgsLog => Path.Combine(_dir.FullName, "args.log");

	private string SelfPid => Path.Combine(_dir.FullName, "self.pid");

	private string ChildPid => Path.Combine(_dir.FullName, "child.pid");

	[Fact]
	public async Task StartAsync_DockerPullDoesNotReturn_ThrowsTimeoutNamingPullAndImage()
	{
		// Arrange
		DockerSettings settings = new(WriteStub(pull: Behavior.Hang, run: Behavior.Succeed), s_short, s_long);

		// Act
		Func<Task> start = () => BrowserServer.StartAsync(settings, TestContext.Current.CancellationToken);

		// Assert
		(await start.Should().ThrowExactlyAsync<TimeoutException>())
			.WithMessage($"docker pull {Image} didn't finish within 1 s; it wrote no output");
	}

	[Fact]
	public async Task StartAsync_DockerRunDoesNotReturn_ThrowsTimeoutNamingRunAndImage()
	{
		// Arrange
		DockerSettings settings = new(WriteStub(pull: Behavior.Succeed, run: Behavior.Hang), s_long, s_short);

		// Act
		Func<Task> start = () => BrowserServer.StartAsync(settings, TestContext.Current.CancellationToken);

		// Assert
		(await start.Should().ThrowExactlyAsync<TimeoutException>())
			.WithMessage($"docker run {Image} didn't finish within 1 s; it wrote no output");
	}

	[Fact]
	public async Task StartAsync_ImageNotLocal_PullsBeforeRunning()
	{
		// Arrange
		DockerSettings settings = new(WriteStub(pull: Behavior.Succeed, run: Behavior.Fail), s_long, s_long);

		// Act
		Func<Task> start = () => BrowserServer.StartAsync(settings, TestContext.Current.CancellationToken);

		// Assert
		(await start.Should().ThrowExactlyAsync<InvalidOperationException>())
			.WithMessage("Couldn't start the browser server in Docker*");
		string[] calls = await File.ReadAllLinesAsync(ArgsLog, TestContext.Current.CancellationToken);
		calls.Should().HaveCount(2);
		calls[0].Should().Be($"pull {Image}");
		calls[1].Split(' ')[0].Should().Be("run");
	}

	[Theory]
	[InlineData("pull")]
	[InlineData("run")]
	public async Task StartAsync_StepTimesOut_KillsDockerProcessTree(string step)
	{
		// Arrange
		DockerSettings settings = step == "pull"
			? new(WriteStub(pull: Behavior.Hang, run: Behavior.Succeed), s_short, s_long)
			: new(WriteStub(pull: Behavior.Succeed, run: Behavior.Hang), s_long, s_short);

		// Act
		Func<Task> start = () => BrowserServer.StartAsync(settings, TestContext.Current.CancellationToken);
		await start.Should().ThrowExactlyAsync<TimeoutException>();

		// Assert
		(int self, int child) = await ReadPidsAsync(TestContext.Current.CancellationToken);
		(await WaitUntilGoneAsync(self)).Should().BeTrue("the docker process should be killed");
		(await WaitUntilGoneAsync(child)).Should().BeTrue("the docker process's child should be killed");
	}

	[Fact]
	public async Task StartAsync_TokenCancelsDockerStep_KillsDockerProcessTree()
	{
		// Arrange
		DockerSettings settings = new(WriteStub(pull: Behavior.Hang, run: Behavior.Succeed), s_long, s_long);
		using CancellationTokenSource cancel =
			CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
		Task<BrowserServer> starting = BrowserServer.StartAsync(settings, cancel.Token);
		(int self, int child) = await ReadPidsAsync(TestContext.Current.CancellationToken);

		// Act
		await cancel.CancelAsync();
		Func<Task> start = () => starting;

		// Assert
		await start.Should().ThrowAsync<OperationCanceledException>();
		(await WaitUntilGoneAsync(self)).Should().BeTrue("the docker process should be killed");
		(await WaitUntilGoneAsync(child)).Should().BeTrue("the docker process's child should be killed");
	}

	[Fact]
	public async Task StartAsync_DockerExitsWhileItsChildHoldsTheOutput_ThrowsWithinStepTimeout()
	{
		// Arrange
		DockerSettings settings = new(
			WriteStub(pull: Behavior.ExitLeavingChild, run: Behavior.Succeed), s_short, s_long);

		// Act
		Func<Task> start = () => BrowserServer.StartAsync(settings, TestContext.Current.CancellationToken)
			.WaitAsync(s_deadline, TestContext.Current.CancellationToken);

		// Assert
		(await start.Should().ThrowExactlyAsync<TimeoutException>())
			.WithMessage($"docker pull {Image} didn't finish within 1 s; it wrote no output");
		string child = await File.ReadAllTextAsync(ChildPid, TestContext.Current.CancellationToken);
		(await WaitUntilGoneAsync(int.Parse(child.Trim(), CultureInfo.InvariantCulture))).Should()
			.BeTrue("the child that outlived docker and holds its output should be killed");
	}

	[Fact]
	public async Task StartAsync_DockerPullTimesOutAfterOutput_ReportsItsLastOutputLine()
	{
		// Arrange
		DockerSettings settings = new(WriteStub(pull: Behavior.HangAfterOutput, run: Behavior.Succeed), s_short, s_long);

		// Act
		Func<Task> start = () => BrowserServer.StartAsync(settings, TestContext.Current.CancellationToken);

		// Assert
		(await start.Should().ThrowExactlyAsync<TimeoutException>())
			.WithMessage(
				$"docker pull {Image} didn't finish within 1 s; its last output was: b0c1: Downloading 12MB/80MB");
	}

	[Fact]
	public async Task StartAsync_PullAndRunFail_ReportsBothErrors()
	{
		// Arrange
		DockerSettings settings = new(WriteStub(pull: Behavior.Fail, run: Behavior.Fail), s_long, s_long);

		// Act
		Func<Task> start = () => BrowserServer.StartAsync(settings, TestContext.Current.CancellationToken);

		// Assert
		(await start.Should().ThrowExactlyAsync<InvalidOperationException>())
			.WithMessage("Couldn't start the browser server in Docker*run failed*pull failed*");
	}

	[Fact]
	public async Task StartAsync_DockerRunTimesOut_RemovesTheContainer()
	{
		// Arrange
		DockerSettings settings = new(WriteStub(pull: Behavior.Succeed, run: Behavior.Hang), s_long, s_short);

		// Act
		Func<Task> start = () => BrowserServer.StartAsync(settings, TestContext.Current.CancellationToken);
		await start.Should().ThrowExactlyAsync<TimeoutException>();

		// Assert
		string[] calls = await File.ReadAllLinesAsync(ArgsLog, TestContext.Current.CancellationToken);
		string[] run = calls.Single(call => call.StartsWith("run ", StringComparison.Ordinal)).Split(' ');
		string container = run[Array.IndexOf(run, "--name") + 1];
		calls.Should().Contain($"rm -f {container}");
	}

	public void Dispose()
	{
		// A failing test may leave the stub and its sleep running; don't let them outlive the run. The name check keeps a
		// pid the system has since given to another process from being killed.
		KillIfStill(SelfPid, "docker");
		KillIfStill(ChildPid, "sleep");

		_dir.Delete(recursive: true);
	}

	// A stand-in for docker: logs its arguments, then does what the step it's asked for should do. Hanging, it records
	// its own pid and its sleeping child's, each written whole by a rename so a reader never sees half of one.
	private string WriteStub(Behavior pull, Behavior run)
	{
		string path = Path.Combine(_dir.FullName, "docker");
		string script = $"""
			#!/bin/sh
			echo "$*" >> '{ArgsLog}'
			case "$1" in
				pull) {Script(pull, "pull")} ;;
				run) {Script(run, "run")} ;;
			esac
			""";
		File.WriteAllText(path, script.ReplaceLineEndings("\n") + "\n");
		File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
		return path;
	}

	private string Script(Behavior behavior, string step)
	{
		return behavior switch
		{
			Behavior.Succeed => "exit 0",
			Behavior.Fail => $"echo '{step} failed' >&2; exit 1",
			Behavior.Hang => $"echo $$ > '{SelfPid}.tmp'; mv '{SelfPid}.tmp' '{SelfPid}'; sleep 300 & "
				+ $"echo $! > '{ChildPid}.tmp'; mv '{ChildPid}.tmp' '{ChildPid}'; wait",
			// Progress as docker writes it without a terminal, ending in a blank line, before the same hang.
			Behavior.HangAfterOutput => "printf 'a9f2: Pulling fs layer\\nb0c1: Downloading 12MB/80MB\\n\\n'; "
				+ Script(Behavior.Hang, step),
			// The sleep inherits the stub's stdout and stderr, so they stay open after the stub exits.
			Behavior.ExitLeavingChild => $"sleep 300 & echo $! > '{ChildPid}.tmp'; mv '{ChildPid}.tmp' '{ChildPid}'; "
				+ "exit 0",
			_ => throw new ArgumentOutOfRangeException(nameof(behavior)),
		};
	}

	private async Task<(int Self, int Child)> ReadPidsAsync(CancellationToken cancellationToken)
	{
		using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		deadline.CancelAfter(s_deadline);
		while (!File.Exists(ChildPid))
		{
			await Task.Delay(TimeSpan.FromMilliseconds(20), deadline.Token);
		}

		string self = await File.ReadAllTextAsync(SelfPid, cancellationToken);
		string child = await File.ReadAllTextAsync(ChildPid, cancellationToken);
		return (
			int.Parse(self.Trim(), CultureInfo.InvariantCulture), int.Parse(child.Trim(), CultureInfo.InvariantCulture));
	}

	// A killed process can take a moment to be reaped, so poll within a bounded deadline rather than check once.
	private static async Task<bool> WaitUntilGoneAsync(int pid)
	{
		Stopwatch elapsed = Stopwatch.StartNew();
		while (IsAlive(pid))
		{
			if (elapsed.Elapsed > s_deadline)
			{
				return false;
			}

			await Task.Delay(TimeSpan.FromMilliseconds(20), TestContext.Current.CancellationToken);
		}

		return true;
	}

	private static void KillIfStill(string pidFile, string name)
	{
		if (!File.Exists(pidFile)
			|| !int.TryParse(File.ReadAllText(pidFile).Trim(), CultureInfo.InvariantCulture, out int pid))
		{
			return;
		}

		try
		{
			using Process process = Process.GetProcessById(pid);
			if (!process.HasExited && process.ProcessName == name)
			{
				process.Kill(entireProcessTree: true);
			}
		}
		catch (ArgumentException)
		{
			// It's gone already.
		}
		catch (InvalidOperationException)
		{
			// It exited between the check and the kill.
		}
	}

	// True while the pid names a process that hasn't exited, so false once it's gone.
	private static bool IsAlive(int pid)
	{
		try
		{
			using Process process = Process.GetProcessById(pid);
			return !process.HasExited;
		}
		catch (ArgumentException)
		{
			return false;
		}
		catch (InvalidOperationException)
		{
			return false;
		}
	}
}
