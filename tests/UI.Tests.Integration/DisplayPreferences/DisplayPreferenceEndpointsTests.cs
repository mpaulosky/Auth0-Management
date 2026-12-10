// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     DisplayPreferenceEndpointsTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

using System.Net;
using System.Text.Json;

using Domain.Abstractions;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using UI.DisplayPreferences;

namespace UI.Tests.Integration.DisplayPreferences;

// The HTTP and cookie side every Display Preference shares, tested once on a made-up "flavor" preference so no slice's
// values are in play; each slice's own tests cover only what it accepts and keeps.
public sealed class DisplayPreferenceEndpointsTests : IAsyncLifetime
{
	// AntiforgeryOptions' default HeaderName: the only place a token can travel when the request has no form body.
	private const string AntiforgeryHeaderName = "RequestVerificationToken";

	private static readonly DisplayPreference s_flavor = new("/flavor", "flavor", "flavor");

	private WebApplication? _app;

	private HttpClient Client => _app!.GetTestClient(); // Set in InitializeAsync, which xUnit runs before each test.

	public async ValueTask InitializeAsync()
	{
		WebApplicationBuilder builder =
			WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
		builder.WebHost.UseTestServer();
		builder.Services.AddAntiforgery();
		builder.Services.AddSingleton<FlavorHandler>();

		_app = builder.Build();
		_app.MapGet("/token", (HttpContext context, IAntiforgery antiforgery) =>
			antiforgery.GetAndStoreTokens(context).RequestToken);
		_app.MapDisplayPreference<FlavorHandler, string>(s_flavor, (handler, value) => handler.Set(value),
			flavor => flavor == "none" ? null : flavor);

		await _app.StartAsync(TestContext.Current.CancellationToken);
	}

	public async ValueTask DisposeAsync()
	{
		if (_app is not null)
		{
			await _app.DisposeAsync();
		}
	}

	[Theory]
	[InlineData("GET")]
	[InlineData("HEAD")]
	public async Task MapDisplayPreference_GetOrHead_ReturnsMethodNotAllowedWithAllowPost(string method)
	{
		// Arrange
		using HttpRequestMessage request = new(new HttpMethod(method), new Uri("/flavor", UriKind.Relative));

		// Act
		using HttpResponseMessage response = await Client.SendAsync(request, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
		response.Content.Headers.Allow.Should().ContainSingle().Which.Should().Be(HttpMethods.Post);
	}

	[Fact]
	public async Task MapDisplayPreference_ValidTokenAndKnownValue_KeepsItInAYearLongEssentialCookieAndRedirects()
	{
		// Arrange
		Antiforgery antiforgery = await GetAntiforgeryAsync();

		// Act
		using HttpResponseMessage response = await PostAsync(antiforgery, "vanilla", "/profile");

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Found);
		response.Headers.Location.Should().Be(new Uri("/profile", UriKind.Relative));
		string setCookie = response.Headers.GetValues("Set-Cookie").Should().ContainSingle().Which;
		setCookie.Should().StartWith("flavor=vanilla;");
		setCookie.Should().ContainEquivalentOf("max-age=31536000");
		setCookie.Should().ContainEquivalentOf("samesite=lax");
		setCookie.Should().ContainEquivalentOf("secure");
		setCookie.Should().ContainEquivalentOf("httponly");
		setCookie.Should().ContainEquivalentOf("path=/");
	}

	[Fact]
	public async Task MapDisplayPreference_ValueKeptAsNoCookie_DeletesTheCookieAndRedirects()
	{
		// Arrange
		Antiforgery antiforgery = await GetAntiforgeryAsync();

		// Act
		using HttpResponseMessage response = await PostAsync(antiforgery, "none", "/profile");

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Found);
		response.Headers.Location.Should().Be(new Uri("/profile", UriKind.Relative));
		string setCookie = response.Headers.GetValues("Set-Cookie").Should().ContainSingle().Which;
		setCookie.Should().StartWith("flavor=;");
		setCookie.Should().ContainEquivalentOf("expires=Thu, 01 Jan 1970");
		setCookie.Should().ContainEquivalentOf("path=/");
	}

	[Fact]
	public async Task MapDisplayPreference_ValueTheSliceRefuses_ReturnsProblemDetailsWithItsCodeAndSetsNoCookie()
	{
		// Arrange
		Antiforgery antiforgery = await GetAntiforgeryAsync();

		// Act
		using HttpResponseMessage response = await PostAsync(antiforgery, "durian", "/profile");

		// Assert
		await ShouldBeProblemAsync(response, "Flavor.Unknown");
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task MapDisplayPreference_MissingOrInvalidToken_RedirectsToTheReturnUrlWithoutACookie(
		bool sendsAToken)
	{
		// Arrange
		Antiforgery antiforgery = sendsAToken
			? await GetAntiforgeryAsync() with { Token = "not-a-valid-token" }
			: new Antiforgery(null, null);

		// Act
		using HttpResponseMessage response = await PostAsync(antiforgery, "vanilla", "/profile");

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Found);
		response.Headers.Location.Should().Be(new Uri("/profile", UriKind.Relative));
		response.Headers.Contains("Set-Cookie").Should().BeFalse();
	}

	[Theory]
	[InlineData(null)]
	[InlineData("application/json")]
	public async Task MapDisplayPreference_NoFormAndNoToken_RedirectsToRootWithoutACookie(string? mediaType)
	{
		// Arrange
		using HttpContent? content = mediaType is null ? null : new StringContent("{}", null, mediaType);

		// Act
		using HttpResponseMessage response = await Client.PostAsync(new Uri("/flavor", UriKind.Relative), content,
			TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Found);
		response.Headers.Location.Should().Be(new Uri("/", UriKind.Relative));
		response.Headers.Contains("Set-Cookie").Should().BeFalse();
	}

	[Theory]
	[InlineData(null)]
	[InlineData("application/json")]
	public async Task MapDisplayPreference_ValidTokenAndNoForm_HandsTheSliceNoValue(string? mediaType)
	{
		// Arrange
		Antiforgery antiforgery = await GetAntiforgeryAsync();
		using HttpRequestMessage request = new(HttpMethod.Post, new Uri("/flavor", UriKind.Relative))
		{
			Content = mediaType is null ? null : new StringContent("{}", null, mediaType),
		};
		request.Headers.Add(AntiforgeryHeaderName, antiforgery.Token);
		request.Headers.Add("Cookie", antiforgery.Cookie);

		// Act
		using HttpResponseMessage response = await Client.SendAsync(request, TestContext.Current.CancellationToken);

		// Assert
		await ShouldBeProblemAsync(response, "Flavor.Missing");
	}

	[Theory]
	[InlineData("https://evil.example")]
	[InlineData("//evil.example")]
	[InlineData("")]
	public async Task MapDisplayPreference_ReturnUrlNotLocal_RedirectsToRoot(string returnUrl)
	{
		// Arrange
		Antiforgery antiforgery = await GetAntiforgeryAsync();

		// Act
		using HttpResponseMessage response = await PostAsync(antiforgery, "vanilla", returnUrl);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Found);
		response.Headers.Location.Should().Be(new Uri("/", UriKind.Relative));
	}

	private static async Task ShouldBeProblemAsync(HttpResponseMessage response, string code)
	{
		string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		(response.Content.Headers.ContentType?.MediaType).Should().Be("application/problem+json");
		using JsonDocument document = JsonDocument.Parse(body);
		document.RootElement.GetProperty("code").GetString().Should().Be(code);
		document.RootElement.GetProperty("detail").GetString().Should().Be($"The {code} message.");
		response.Headers.Contains("Set-Cookie").Should().BeFalse();
	}

	private async Task<Antiforgery> GetAntiforgeryAsync()
	{
		using HttpResponseMessage response =
			await Client.GetAsync(new Uri("/token", UriKind.Relative), TestContext.Current.CancellationToken);
		string token = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
		string cookie = response.Headers.GetValues("Set-Cookie").Single().Split(';')[0];

		return new Antiforgery(token, cookie);
	}

	private async Task<HttpResponseMessage> PostAsync(Antiforgery antiforgery, string flavor, string returnUrl)
	{
		List<KeyValuePair<string?, string?>> fields = [new("flavor", flavor), new("returnUrl", returnUrl)];
		if (antiforgery.Token is not null)
		{
			fields.Add(new KeyValuePair<string?, string?>("__RequestVerificationToken", antiforgery.Token));
		}

		using HttpRequestMessage request = new(HttpMethod.Post, new Uri("/flavor", UriKind.Relative))
		{
			Content = new FormUrlEncodedContent(fields),
		};
		if (antiforgery.Cookie is not null)
		{
			request.Headers.Add("Cookie", antiforgery.Cookie);
		}

		return await Client.SendAsync(request, TestContext.Current.CancellationToken);
	}

	private sealed record Antiforgery(string? Token, string? Cookie);

	private sealed class FlavorHandler
	{
		private readonly string[] _flavors = ["vanilla", "none"];

		public Result<string> Set(string? value)
		{
			if (value is null)
			{
				return Fail("Flavor.Missing");
			}

			return _flavors.Contains(value) ? Result.Ok(value) : Fail("Flavor.Unknown");
		}

		private static Result<string> Fail(string code)
		{
			return Result.Fail<string>(code, $"The {code} message.");
		}
	}
}
