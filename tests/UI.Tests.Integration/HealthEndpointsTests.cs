using System.Net;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace UI.Tests.Integration;

public class HealthEndpointsTests
{
	[Theory]
	[InlineData("/health", "Development", HttpStatusCode.OK)]
	[InlineData("/alive", "Development", HttpStatusCode.OK)]
	[InlineData("/health", "Production", HttpStatusCode.NotFound)]
	[InlineData("/alive", "Production", HttpStatusCode.NotFound)]
	public async Task GetHealthEndpoint_Environment_MapsOnlyInDevelopment(string path, string environment,
		HttpStatusCode expected)
	{
		// Arrange
		using WebApplicationFactory<Program> baseFactory = new();
		using WebApplicationFactory<Program> factory =
			baseFactory.WithWebHostBuilder(builder => builder.UseEnvironment(environment));
		using HttpClient client = factory.CreateClient();

		// Act
		HttpResponseMessage response =
			await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(expected);
	}
}
