// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     TestOnlyEndpointsFixture.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace UI.Tests.Integration.Fixtures;

/// <summary>
///   The app as <see cref="NoTestAuthWebApplicationFactory" /> runs it, plus the endpoints
///   <see cref="TestOnlyEndpointsStartupFilter" /> maps. It's a separate app, so a test using the unmodified
///   <see cref="NoTestAuthWebApplicationFactory" /> still sees only the app's own endpoints.
/// </summary>
public sealed class TestOnlyEndpointsFixture : IAsyncDisposable
{
	private readonly NoTestAuthWebApplicationFactory _baseFactory = new();

	/// <summary>
	///   Initializes the fixture's factory.
	/// </summary>
	public TestOnlyEndpointsFixture()
	{
		Factory = _baseFactory.WithWebHostBuilder(builder =>
			builder.ConfigureTestServices(services =>
				services.AddTransient<IStartupFilter, TestOnlyEndpointsStartupFilter>()));
	}

	/// <summary>
	///   The factory for the app with the test-only endpoints.
	/// </summary>
	public WebApplicationFactory<Program> Factory { get; }

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		// Disposing the base factory disposes the factories derived from it too.
		await _baseFactory.DisposeAsync().ConfigureAwait(false);
	}
}
