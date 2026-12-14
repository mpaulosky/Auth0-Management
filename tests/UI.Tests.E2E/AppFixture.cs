// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AppFixture.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.E2E
// =============================================

using System.Diagnostics.CodeAnalysis;

using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;

using Domain.Constants;

using Microsoft.Playwright;

namespace UI.Tests.E2E;

/// <summary>
///   Starts the app through the AppHost and connects to a browser in Playwright's Docker image, once for all the E2E
///   tests.
/// </summary>
[SuppressMessage(
	"Maintainability", "CA1515", Justification = "xUnit passes it to the public HomeTests' constructor, so it must be public.")]
public sealed class AppFixture : IAsyncLifetime
{
	// Room for the browser server's whole start: its pull and run under their own timeouts, then up to 3 minutes to
	// listen. A shorter limit would cut a slow pull short with "A task was canceled" before the pull's timeout says why.
	private static readonly TimeSpan s_startupTimeout =
		DockerSettings.Default.PullTimeout + DockerSettings.Default.RunTimeout + TimeSpan.FromMinutes(3);

	private DistributedApplication? _application;
	private BrowserServer? _server;
	private IPlaywright? _playwright;
	private IBrowser? _browser;

	/// <summary>The app's address.</summary>
	public Uri BaseAddress { get; private set; } = new("http://127.0.0.1/");

	/// <summary>The browser.</summary>
	public IBrowser Browser => _browser ?? throw new InvalidOperationException("The fixture hasn't started yet.");

	/// <inheritdoc />
	public async ValueTask InitializeAsync()
	{
		using CancellationTokenSource startupTimeout = new(s_startupTimeout);
		Task<BrowserServer> server = BrowserServer.StartAsync(startupTimeout.Token);

		// The http profile needs no developer certificate, so the tests run in CI too (see AppHost.Tests.Integration).
		IDistributedApplicationTestingBuilder builder = await DistributedApplicationTestingBuilder
			.CreateAsync<global::Projects.AppHost>(["--DOTNET_LAUNCH_PROFILE=http"], startupTimeout.Token)
			.ConfigureAwait(false);

		// The app needs Auth0 settings to start. The .invalid domain never resolves, so a run without a real tenant
		// can't reach one; a user secret or environment variable with a real value wins.
		builder.Configuration["Auth0:Domain"] ??= "auth0.placeholder.invalid";
		builder.Configuration["Auth0:ClientId"] ??= "placeholder-client-id";
		builder.Configuration["Auth0:ClientSecret"] ??= "placeholder-client-secret";
		builder.Configuration["Auth0:Management:Domain"] ??= "management.placeholder.invalid";
		builder.Configuration["Auth0:Management:ClientId"] ??= "placeholder-management-client-id";
		builder.Configuration["Auth0:Management:ClientSecret"] ??= "placeholder-management-client-secret";
		_application = await builder.BuildAsync(startupTimeout.Token).ConfigureAwait(false);
		await _application.StartAsync(startupTimeout.Token).ConfigureAwait(false);
		await _application.ResourceNotifications.WaitForResourceHealthyAsync(
			ApplicationConstants.Website, WaitBehavior.StopOnResourceUnavailable, startupTimeout.Token).ConfigureAwait(false);
		BaseAddress = _application.GetEndpoint(ApplicationConstants.Website, "http");

		_server = await server.ConfigureAwait(false);
		_playwright = await Playwright.CreateAsync().ConfigureAwait(false);
		_browser = await _playwright.Chromium.ConnectAsync(_server.Endpoint).ConfigureAwait(false);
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

		if (_application is not null)
		{
			await _application.DisposeAsync().ConfigureAwait(false);
		}
	}
}
