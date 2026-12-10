// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     GuardFailureEndpointsFixture.cs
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
///   <see cref="GuardFailureEndpointsStartupFilter" /> maps. It's a separate app from both
///   <see cref="NoTestAuthWebApplicationFactory" /> and <see cref="TestOnlyEndpointsFixture" />, so enumerating their
///   endpoints still succeeds while these ones fail it.
/// </summary>
public sealed class GuardFailureEndpointsFixture : IAsyncDisposable
{
	private readonly NoTestAuthWebApplicationFactory _baseFactory = new();

	/// <summary>
	///   Initializes the fixture's factory.
	/// </summary>
	public GuardFailureEndpointsFixture()
	{
		Factory = _baseFactory.WithWebHostBuilder(builder =>
			builder.ConfigureTestServices(services =>
				services.AddTransient<IStartupFilter, GuardFailureEndpointsStartupFilter>()));
	}

	/// <summary>
	///   The factory for the app with the endpoints the guard can't fill or doesn't name.
	/// </summary>
	public WebApplicationFactory<Program> Factory { get; }

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		// Disposing the base factory disposes the factories derived from it too.
		await _baseFactory.DisposeAsync().ConfigureAwait(false);
	}
}
