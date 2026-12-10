// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ManagementSecretLeakTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

using System.Collections.Concurrent;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using UI.Components.Features.Authentication;
using UI.Components.Features.Users;
using UI.Tests.Integration.Fixtures;

namespace UI.Tests.Integration.Components.Features.Users;

public class ManagementSecretLeakTests : IClassFixture<UiWebApplicationFactory>
{
	private readonly UiWebApplicationFactory _factory;

	public ManagementSecretLeakTests(UiWebApplicationFactory factory)
	{
		ArgumentNullException.ThrowIfNull(factory);

		_factory = factory;
	}

	[Fact]
	public async Task VisitorAndUserJourneys_NeverExposeTheManagementClientSecret()
	{
		// Arrange
		using CapturingLoggerProvider capturingLoggerProvider = new();
		await using WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
			builder.ConfigureTestServices(services =>
				services.AddSingleton<ILoggerProvider>(capturingLoggerProvider)));
		using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		ManagementApiOptions managementOptions =
			factory.Services.GetRequiredService<IOptions<ManagementApiOptions>>().Value;
		IManagementApi managementApi = factory.Services.GetRequiredService<IManagementApi>();
		List<HttpResponseMessage> responses = [];

		// Act
		responses.Add(await client.GetAsync(new Uri("/", UriKind.Relative), cancellationToken));
		client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeaderName, "a-user");
		responses.Add(await client.GetAsync(new Uri("/", UriKind.Relative), cancellationToken));
		responses.Add(await client.GetAsync(new Uri("/profile", UriKind.Relative), cancellationToken));
		responses.Add(await client.GetAsync(
			new Uri($"{AuthenticationEndpoints.LoginPath}?returnUrl=%2F", UriKind.Relative), cancellationToken));
		List<string> exposedText = [];
		foreach (HttpResponseMessage response in responses)
		{
			exposedText.Add(await response.Content.ReadAsStringAsync(cancellationToken));
			exposedText.Add(response.Headers.ToString());
		}

		// Assert
		managementOptions.ClientSecret.Should().Be(UiWebApplicationFactory.PlaceholderManagementClientSecret,
			"the app must hold the Management secret for the journeys to show it stays inside");
		managementApi.Should().NotBeNull();
		exposedText.Should().NotContain(text =>
			text.Contains(UiWebApplicationFactory.PlaceholderManagementClientSecret, StringComparison.Ordinal));
		capturingLoggerProvider.Messages.Should().NotContain(message =>
			message.Contains(UiWebApplicationFactory.PlaceholderManagementClientSecret, StringComparison.Ordinal));
	}

	private sealed class CapturingLoggerProvider : ILoggerProvider
	{
		// The test server logs after the client already has the response, so a ConcurrentQueue lets the test read
		// while the server writes.
		public ConcurrentQueue<string> Messages { get; } = new();

		public ILogger CreateLogger(string categoryName) => new CapturingLogger(Messages);

		public void Dispose()
		{
		}

		private sealed class CapturingLogger(ConcurrentQueue<string> messages) : ILogger
		{
			public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

			public bool IsEnabled(LogLevel logLevel) => true;

			public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
				Func<TState, Exception?, string> formatter)
			{
				messages.Enqueue($"{formatter(state, exception)} {exception}");
			}
		}
	}
}
