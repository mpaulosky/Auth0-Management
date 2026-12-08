// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     HeaderSignInGuardTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Integration
// =============================================

using System.Net;
using System.Text.RegularExpressions;

using Domain.Constants;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.StaticAssets;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;

using UI.Components.Features.Authentication;
using UI.Components.Features.Palettes;
using UI.Components.Features.Themes;
using UI.Tests.Integration.Fixtures;

namespace UI.Tests.Integration.Components.Features.Authentication;

/// <summary>
///   Guards that no code in the app (middleware, an <c>IClaimsTransformation</c> or anything else that sets
///   <c>HttpContext.User</c>) signs a caller in from <see cref="TestAuthHandler" />'s request headers once the handler
///   itself is gone. The pages and endpoints come from the app's own endpoint data sources, so one mapped later is
///   covered without editing this test.
/// </summary>
public partial class HeaderSignInGuardTests : IClassFixture<NoTestAuthWebApplicationFactory>,
	IClassFixture<TestOnlyEndpointsFixture>
{
	private const string AlternateRoleClaimType = "https://auth0-management-app/roles";

	// The value a route parameter without a constraint, or with an alpha one, is filled with.
	private const string PlaceholderWord = "placeholder";

	private const string AntiforgeryFieldName = "__RequestVerificationToken";

	private readonly NoTestAuthWebApplicationFactory _factory;

	private readonly TestOnlyEndpointsFixture _testOnlyEndpoints;

	public HeaderSignInGuardTests(NoTestAuthWebApplicationFactory factory, TestOnlyEndpointsFixture testOnlyEndpoints)
	{
		ArgumentNullException.ThrowIfNull(factory);
		ArgumentNullException.ThrowIfNull(testOnlyEndpoints);

		_factory = factory;
		_testOnlyEndpoints = testOnlyEndpoints;
	}

	[GeneratedRegex("<input[^>]*name=\"__RequestVerificationToken\"[^>]*>")]
	private static partial Regex AntiforgeryInputPattern();

	[GeneratedRegex("value=\"([^\"]*)\"")]
	private static partial Regex ValueAttributePattern();

	public static TheoryData<string?, string?> HeaderSets =>
		new()
		{
			{ null, null },
			{ "Admin", null },
			{ "Admin", AlternateRoleClaimType },
			{ "[\"User\",\"Admin\"]", null },
		};

	[Theory]
	[MemberData(nameof(HeaderSets))]
	public async Task RequestAuthorizedEndpoints_TestAuthHeadersWithoutTestAuthHandler_AreChallengedLikeAVisitor(
		string? roleClaimValue, string? roleClaimType)
	{
		// Arrange
		IReadOnlyList<MappedEndpoint> endpoints =
			[.. MappedEndpoints(_factory).Where(endpoint => endpoint.RequiresAuthorization)];
		endpoints.Select(endpoint => endpoint.Path).Should().Contain(["/profile", "/admin/users"],
			"the enumeration must find the app's authorized pages");

		// Act and Assert
		await ShouldBeChallengedLikeAVisitorAsync(_factory, endpoints, roleClaimValue, roleClaimType);
	}

	[Theory]
	[MemberData(nameof(HeaderSets))]
	public async Task RequestAuthorizedEndpoints_EndpointWithRouteParameter_IsChallengedLikeAVisitor(
		string? roleClaimValue, string? roleClaimType)
	{
		// Arrange
		string placeholderPath = TestOnlyEndpointsStartupFilter.GuardedPattern.Replace("{id}", PlaceholderWord,
			StringComparison.Ordinal);
		IReadOnlyList<MappedEndpoint> endpoints =
			[.. MappedEndpoints(_testOnlyEndpoints.Factory).Where(endpoint => endpoint.RequiresAuthorization)];
		endpoints.Select(endpoint => endpoint.Path).Should().Contain(placeholderPath,
			"the enumeration must fill the route parameter with a placeholder instead of dropping the endpoint");

		// Act and Assert
		await ShouldBeChallengedLikeAVisitorAsync(_testOnlyEndpoints.Factory,
			[.. endpoints.Where(endpoint => endpoint.Path == placeholderPath)], roleClaimValue, roleClaimType);
	}

	[Theory]
	[MemberData(nameof(HeaderSets))]
	public async Task RequestAuthorizedEndpoints_EndpointWithAuthorizationPolicyMetadata_IsChallengedLikeAVisitor(
		string? roleClaimValue, string? roleClaimType)
	{
		// Arrange
		RouteEndpoint policyEndpoint = RouteEndpoints(_testOnlyEndpoints.Factory)
			.Single(endpoint => endpoint.RoutePattern.RawText == TestOnlyEndpointsStartupFilter.PolicyPath);
		policyEndpoint.Metadata.GetMetadata<AuthorizationPolicy>().Should().NotBeNull();
		policyEndpoint.Metadata.GetMetadata<IAuthorizeData>().Should().BeNull(
			"the endpoint must be secured by AuthorizationPolicy metadata alone");
		IReadOnlyList<MappedEndpoint> endpoints =
			[.. MappedEndpoints(_testOnlyEndpoints.Factory).Where(endpoint => endpoint.RequiresAuthorization)];
		endpoints.Select(endpoint => endpoint.Path).Should().Contain(TestOnlyEndpointsStartupFilter.PolicyPath,
			"an endpoint with AuthorizationPolicy metadata and no IAuthorizeData still requires authorization");

		// Act and Assert
		await ShouldBeChallengedLikeAVisitorAsync(_testOnlyEndpoints.Factory,
			[.. endpoints.Where(endpoint => endpoint.Path == TestOnlyEndpointsStartupFilter.PolicyPath)],
			roleClaimValue, roleClaimType);
	}

	[Theory]
	[MemberData(nameof(HeaderSets))]
	public async Task RequestAnonymousEndpoints_TestAuthHeadersWithoutTestAuthHandler_AnswerAsWithoutHeaders(
		string? roleClaimValue, string? roleClaimType)
	{
		// Arrange
		IReadOnlyList<MappedEndpoint> endpoints =
			[.. MappedEndpoints(_factory).Where(endpoint => !endpoint.RequiresAuthorization)];
		endpoints.Select(endpoint => endpoint.Path).Should().Contain(
			[
				"/", AuthenticationEndpoints.LoginPath, AuthenticationEndpoints.LogoutPath, ThemeEndpoints.Path,
				PaletteEndpoints.Path,
			],
			"the enumeration must find the app's anonymous pages and endpoints");
		WebApplicationFactoryClientOptions options = new() { AllowAutoRedirect = false };
		using HttpClient plainClient = _factory.CreateClient(options);
		using HttpClient headerClient = _factory.CreateClient(options);
		AddTestAuthHeaders(headerClient, roleClaimValue, roleClaimType);

		// The two clients must send the same requests in the same order, so that their cookie jars (antiforgery, Theme
		// and Palette cookies) stay aligned and each comparison sees the same state.
		string plainToken = await ScrapeAntiforgeryTokenAsync(plainClient);
		string headerToken = await ScrapeAntiforgeryTokenAsync(headerClient);

		foreach (MappedEndpoint endpoint in endpoints)
		{
			// Act
			using HttpResponseMessage expected = await SendAsync(plainClient, endpoint, plainToken);
			using HttpResponseMessage actual = await SendAsync(headerClient, endpoint, headerToken);
			string body = await actual.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

			// Assert
			ShouldHaveReachedTheEndpoint(expected, endpoint);
			actual.StatusCode.Should().Be(expected.StatusCode, "{0} must answer as it does without the headers",
				endpoint);
			WithoutQuery(actual.Headers.Location).Should().Be(WithoutQuery(expected.Headers.Location),
				"{0} must redirect as it does without the headers", endpoint);
			body.Should().NotContain("Log out", "{0} must not show the signed-in nav bar", endpoint);
		}
	}

	[Fact]
	public async Task GetHome_TestAuthHeadersWithoutTestAuthHandler_ShowsVisitorNavBar()
	{
		// Arrange
		using HttpClient client = _factory.CreateClient();
		AddTestAuthHeaders(client, "Admin", null);

		// Act
		HttpResponseMessage response =
			await client.GetAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);
		string html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		html.Should().Contain("Log in");
		html.Should().NotContain("Log out");
		html.Should().NotContain("Welcome!");
	}

	private static void AddTestAuthHeaders(HttpClient client, string? roleClaimValue, string? roleClaimType)
	{
		client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeaderName, "a-user");

		if (roleClaimValue is not null)
		{
			client.DefaultRequestHeaders.Add(TestAuthHandler.RoleClaimHeaderName, roleClaimValue);
		}

		if (roleClaimType is not null)
		{
			client.DefaultRequestHeaders.Add(TestAuthHandler.RoleClaimTypeHeaderName, roleClaimType);
		}
	}

	private static async Task ShouldBeChallengedLikeAVisitorAsync(WebApplicationFactory<Program> factory,
		IReadOnlyList<MappedEndpoint> endpoints, string? roleClaimValue, string? roleClaimType)
	{
		endpoints.Should().NotBeEmpty("there must be an endpoint to challenge");
		using HttpClient client =
			factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
		AddTestAuthHeaders(client, roleClaimValue, roleClaimType);

		foreach (MappedEndpoint endpoint in endpoints)
		{
			using HttpResponseMessage response = await SendAsync(client, endpoint, antiforgeryToken: null);

			response.StatusCode.Should().Be(HttpStatusCode.Found, "{0} must be challenged like a Visitor", endpoint);
			Uri? location = response.Headers.Location;
			location.Should().NotBeNull("{0} must redirect to the login path", endpoint);
			// NotBeNull above fails the test first, so location isn't null here.
			string locationText = location!.OriginalString;
			locationText.Should().StartWith(AuthenticationEndpoints.LoginPath + "?",
				"{0} must redirect to the login path", endpoint);
			Dictionary<string, StringValues> query =
				QueryHelpers.ParseQuery(locationText[locationText.IndexOf('?', StringComparison.Ordinal)..]);
			query["returnUrl"].ToString().Should().Be(endpoint.Path, "{0} must return to itself after login",
				endpoint);
		}
	}

	// A plain request to an antiforgery-protected POST endpoint fails the endpoint's own token check, which answers
	// alike with or without the headers. These checks prove the plain client got past it.
	private static void ShouldHaveReachedTheEndpoint(HttpResponseMessage response, MappedEndpoint endpoint)
	{
		if (HttpMethods.IsGet(endpoint.Method))
		{
			return;
		}

		switch (endpoint.Path)
		{
			case ThemeEndpoints.Path:
				SetCookies(response).Should().Contain(
					cookie => cookie.StartsWith(ApplicationConstants.ThemeCookie + "=", StringComparison.Ordinal),
					"{0} must reach the endpoint and set the Theme cookie", endpoint);
				break;
			case PaletteEndpoints.Path:
				SetCookies(response).Should().Contain(
					cookie => cookie.StartsWith(ApplicationConstants.PaletteCookie + "=", StringComparison.Ordinal),
					"{0} must reach the endpoint and set the Palette cookie", endpoint);
				break;
			case AuthenticationEndpoints.LogoutPath:
				response.StatusCode.Should().Be(HttpStatusCode.Found, "{0} must sign out", endpoint);
				WithoutQuery(response.Headers.Location).Should().Be(
					$"https://{UiWebApplicationFactory.PlaceholderDomain}/v2/logout",
					"{0} must reach the endpoint and redirect to Auth0's end-session endpoint, not home", endpoint);
				break;
		}
	}

	private static IEnumerable<string> SetCookies(HttpResponseMessage response) =>
		response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? values) ? values : [];

	// The Visitor's Theme and Palette forms render the token, bound to the client's own antiforgery cookie.
	private static async Task<string> ScrapeAntiforgeryTokenAsync(HttpClient client)
	{
		using HttpResponseMessage response =
			await client.GetAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);
		string html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
		Match inputTag = AntiforgeryInputPattern().Match(html);
		inputTag.Success.Should().BeTrue("the Visitor's Theme and Palette forms must render an antiforgery token");

		return WebUtility.HtmlDecode(ValueAttributePattern().Match(inputTag.Value).Groups[1].Value);
	}

	private static async Task<HttpResponseMessage> SendAsync(HttpClient client, MappedEndpoint endpoint,
		string? antiforgeryToken)
	{
		using HttpRequestMessage request =
			new(new HttpMethod(endpoint.Method), new Uri(endpoint.Path, UriKind.Relative));
		if (!HttpMethods.IsGet(endpoint.Method))
		{
			List<KeyValuePair<string, string>> fields = [new("returnUrl", "/profile")];
			if (antiforgeryToken is not null)
			{
				fields.Add(new KeyValuePair<string, string>(AntiforgeryFieldName, antiforgeryToken));
			}

			switch (endpoint.Path)
			{
				case ThemeEndpoints.Path:
					fields.Add(new KeyValuePair<string, string>("theme", "dark"));
					break;
				case PaletteEndpoints.Path:
					fields.Add(new KeyValuePair<string, string>("palette", "rose"));
					break;
			}

			request.Content = new FormUrlEncodedContent(fields);
		}

		return await client.SendAsync(request, TestContext.Current.CancellationToken);
	}

	private static string? WithoutQuery(Uri? location)
	{
		if (location is null)
		{
			return null;
		}

		string text = location.OriginalString;
		int query = text.IndexOf('?', StringComparison.Ordinal);

		return query < 0 ? text : text[..query];
	}

	/// <summary>
	///   Every route endpoint the app maps that a plain request can reach, with the one method the test sends it.
	/// </summary>
	private static IReadOnlyList<MappedEndpoint> MappedEndpoints(WebApplicationFactory<Program> factory)
	{
		return
		[
			.. RouteEndpoints(factory)
				// MapStaticAssets' endpoints serve files from wwwroot with no app code, there are many of them, and
				// some need content negotiation. Their data source type is internal, so they're recognized by their
				// StaticAssetDescriptor metadata.
				.Where(endpoint => endpoint.Metadata.GetMetadata<StaticAssetDescriptor>() is null)
				// A plain request can't fill in a route parameter's value, so an endpoint whose pattern has one
				// can't be reached. This also leaves out MapStaticAssets' Development-only {**path:file} fallback,
				// which carries no StaticAssetDescriptor.
				.Where(endpoint => endpoint.RoutePattern.Parameters.Count == 0)
				.Select(endpoint => new MappedEndpoint(
					MethodFor(endpoint),
					LiteralPath(endpoint.RoutePattern),
					endpoint.Metadata.GetMetadata<IAuthorizeData>() is not null
					&& endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null))
				.Distinct(),
		];
	}

	private static IEnumerable<RouteEndpoint> RouteEndpoints(WebApplicationFactory<Program> factory)
	{
		CompositeEndpointDataSource composite =
			(CompositeEndpointDataSource)factory.Services.GetRequiredService<EndpointDataSource>();

		return composite.DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>();
	}

	private static string MethodFor(RouteEndpoint endpoint)
	{
		IReadOnlyList<string> methods =
			endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [HttpMethods.Get];
		if (methods.Count == 0 || methods.Any(HttpMethods.IsGet))
		{
			return HttpMethods.Get;
		}

		return methods.First(method => !HttpMethods.IsHead(method));
	}

	private static string LiteralPath(RoutePattern pattern) =>
		"/" + string.Join("/", pattern.PathSegments.Select(segment =>
			string.Concat(segment.Parts.Cast<RoutePatternLiteralPart>().Select(part => part.Content))));

	private sealed record MappedEndpoint(string Method, string Path, bool RequiresAuthorization)
	{
		public override string ToString() => $"{Method} {Path}";
	}
}
