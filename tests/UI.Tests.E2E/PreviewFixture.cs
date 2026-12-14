// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     PreviewFixture.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.E2E
// =============================================

using System.Diagnostics.CodeAnalysis;

using Microsoft.Playwright;

using UI.Preview;

namespace UI.Tests.E2E;

/// <summary>
///   Starts the preview's host (the app's own Program with a made-up Admin and made-up Users) on a loopback port, and
///   connects to a browser in Playwright's Docker image, which shares the host's network and so reaches it.
/// </summary>
[SuppressMessage(
	"Maintainability", "CA1515",
	Justification = "xUnit passes it to the public UsersListLayoutTests' constructor, so it must be public.")]
public sealed class PreviewFixture : IAsyncLifetime
{
	// Room for the browser server's whole start: its pull and run under their own timeouts, then up to 3 minutes to
	// listen. A shorter limit would cut a slow pull short with "A task was canceled" before the pull's timeout says why.
	private static readonly TimeSpan s_startupTimeout =
		DockerSettings.Default.PullTimeout + DockerSettings.Default.RunTimeout + TimeSpan.FromMinutes(3);

	private PreviewHost? _host;
	private BrowserServer? _server;
	private IPlaywright? _playwright;
	private IBrowser? _browser;

	/// <summary>The preview host's address.</summary>
	public Uri BaseAddress => _host?.Address ?? throw new InvalidOperationException("The fixture hasn't started yet.");

	/// <summary>The browser.</summary>
	public IBrowser Browser => _browser ?? throw new InvalidOperationException("The fixture hasn't started yet.");

	/// <inheritdoc />
	public async ValueTask InitializeAsync()
	{
		// xUnit doesn't call DisposeAsync when InitializeAsync throws, so dispose whatever started before rethrowing.
		try
		{
			_host = PreviewHost.Start(0);

			using CancellationTokenSource startupTimeout = new(s_startupTimeout);
			_server = await BrowserServer.StartAsync(startupTimeout.Token).ConfigureAwait(false);
			_playwright = await Playwright.CreateAsync().ConfigureAwait(false);
			_browser = await _playwright.Chromium.ConnectAsync(_server.Endpoint).ConfigureAwait(false);
		}
		catch
		{
			await DisposeAsync().ConfigureAwait(false);
			throw;
		}
	}

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		if (_browser is not null)
		{
			await _browser.DisposeAsync().ConfigureAwait(false);
		}

		_playwright?.Dispose();
		if (_server is not null)
		{
			await _server.DisposeAsync().ConfigureAwait(false);
		}

		if (_host is not null)
		{
			await _host.DisposeAsync().ConfigureAwait(false);
		}
	}
}
