// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     PostOnlyEndpointTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

using System.Net;

using Microsoft.AspNetCore.Http;

using UI.Components.Features.Authentication;
using UI.Components.Features.Palettes;
using UI.Components.Features.Themes;
using UI.Tests.Integration.Fixtures;

namespace UI.Tests.Integration;

// The Theme, Palette and Log out endpoints change state, so each answers only POST. They belong to three slices and
// are mapped together in Program.cs, so their shared method rule is tested here rather than in one slice's tests.
public class PostOnlyEndpointTests : IClassFixture<UiWebApplicationFactory>
{
	private readonly UiWebApplicationFactory _factory;

	public PostOnlyEndpointTests(UiWebApplicationFactory factory)
	{
		ArgumentNullException.ThrowIfNull(factory);

		_factory = factory;
	}

	[Theory]
	[InlineData(ThemeEndpoints.Path)]
	[InlineData(PaletteEndpoints.Path)]
	[InlineData(AuthenticationEndpoints.LogoutPath)]
	public async Task HeadRequest_PostOnlyEndpoint_ReturnsMethodNotAllowedWithAllowPostOnly(string path)
	{
		// Arrange
		using HttpClient client = _factory.CreateClient();
		using HttpRequestMessage request = new(HttpMethod.Head, new Uri(path, UriKind.Relative));

		// Act
		HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
		response.Content.Headers.Allow.Should().ContainSingle().Which.Should().Be(HttpMethods.Post);
	}
}
