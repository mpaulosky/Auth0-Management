using System.Net;

using Domain.Constants;

using Microsoft.AspNetCore.Mvc.Testing;

namespace UI.Tests.Integration;

public class AppTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
	[Fact]
	public async Task GetRoot_Always_ReturnsTheHomePage()
	{
		// Arrange
		using HttpClient client = factory.CreateClient();

		// Act
		HttpResponseMessage response = await client.GetAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Contain(ApplicationConstants.AppName);
	}

	[Fact]
	public async Task GetUnknownPath_Always_ReturnsTheNotFoundPage()
	{
		// Arrange
		using HttpClient client = factory.CreateClient();

		// Act
		HttpResponseMessage response =
			await client.GetAsync(new Uri("/no-such-page", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NotFound);
		(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Should().Contain("Not found");
	}
}
