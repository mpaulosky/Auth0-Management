// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ProgramTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

using System.Net;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using UI.Tests.Integration.Fixtures;

namespace UI.Tests.Integration;

public class ProgramTests : IClassFixture<UiWebApplicationFactory>
{
	private const string ErrorPageText = "Something went wrong";

	private readonly UiWebApplicationFactory _factory;

	public ProgramTests(UiWebApplicationFactory factory)
	{
		ArgumentNullException.ThrowIfNull(factory);

		_factory = factory;
	}

	[Theory]
	[InlineData("Production", true)]
	[InlineData("Development", false)]
	public async Task GetThrowingRoute_ByEnvironment_RendersErrorPageOnlyOutsideDevelopment(string environment,
		bool rendersErrorPage)
	{
		// Arrange
		using WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
		{
			builder.UseEnvironment(environment);
			builder.ConfigureTestServices(services =>
				services.AddTransient<IStartupFilter, ThrowingRouteStartupFilter>());
		});
		using HttpClient client = factory.CreateClient();

		// Act
		HttpResponseMessage response = await client.GetAsync(new Uri(ThrowingRouteStartupFilter.Path, UriKind.Relative),
			TestContext.Current.CancellationToken);
		string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
		body.Contains(ErrorPageText, StringComparison.Ordinal).Should().Be(rendersErrorPage);
	}

	[Theory]
	[InlineData("Production", true)]
	[InlineData("Development", false)]
	public async Task GetHome_OverHttpsByEnvironment_SendsStrictTransportSecurityOnlyOutsideDevelopment(
		string environment, bool sendsHsts)
	{
		// Arrange
		// UseHsts skips plain HTTP and the localhost hosts, so the request goes over https to another host.
		using WebApplicationFactory<Program> factory =
			_factory.WithWebHostBuilder(builder => builder.UseEnvironment(environment));
		using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			BaseAddress = new Uri("https://app.test"),
		});

		// Act
		HttpResponseMessage response =
			await client.GetAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		response.Headers.Contains("Strict-Transport-Security").Should().Be(sendsHsts);
	}

	[Fact]
	public async Task GetHome_OverHttp_RedirectsToHttps()
	{
		// Arrange
		// TestServer configures no HTTPS port, so without one UseHttpsRedirection does nothing.
		using WebApplicationFactory<Program> factory =
			_factory.WithWebHostBuilder(builder => builder.UseSetting("https_port", "5001"));
		using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			BaseAddress = new Uri("http://localhost"),
			AllowAutoRedirect = false,
		});

		// Act
		HttpResponseMessage response =
			await client.GetAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.TemporaryRedirect);
		response.Headers.Location.Should().Be(new Uri("https://localhost:5001/"));
	}
}
