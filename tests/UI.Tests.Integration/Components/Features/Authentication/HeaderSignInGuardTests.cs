// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     HeaderSignInGuardTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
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
	IClassFixture<TestOnlyEndpointsFixture>, IClassFixture<GuardFailureEndpointsFixture>
{
	private const string AlternateRoleClaimType = "https://auth0-management-app/roles";

	// The value a route parameter without a constraint, or with an alpha one, is filled with.
	private const string PlaceholderWord = "placeholder";

	// A fixed GUID, so a guid-constrained route parameter matches and every run requests the same path.
	private const string PlaceholderGuid = "6f1c2a8e-4b3d-4e5f-9a7b-1c2d3e4f5a6b";

	// MapStaticAssets maps it only in Development, as a GET fallback for files outside its manifest.
	private const string StaticAssetsFallbackPattern = "{**path:file}";

	private const string AntiforgeryFieldName = "__RequestVerificationToken";

	private readonly NoTestAuthWebApplicationFactory _factory;

	private readonly TestOnlyEndpointsFixture _testOnlyEndpoints;

	private readonly GuardFailureEndpointsFixture _guardFailureEndpoints;

	public HeaderSignInGuardTests(NoTestAuthWebApplicationFactory factory, TestOnlyEndpointsFixture testOnlyEndpoints,
		GuardFailureEndpointsFixture guardFailureEndpoints)
	{
		ArgumentNullException.ThrowIfNull(factory);
		ArgumentNullException.ThrowIfNull(testOnlyEndpoints);
		ArgumentNullException.ThrowIfNull(guardFailureEndpoints);

		_factory = factory;
		_testOnlyEndpoints = testOnlyEndpoints;
		_guardFailureEndpoints = guardFailureEndpoints;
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

		// Act
		// The helper requests each endpoint in turn and checks its answer.
		await ShouldBeChallengedLikeAVisitorAsync(_factory, endpoints, roleClaimValue, roleClaimType);

		// Assert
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

		// Act
		// The helper requests each endpoint in turn and checks its answer.
		await ShouldBeChallengedLikeAVisitorAsync(_testOnlyEndpoints.Factory,
			[.. endpoints.Where(endpoint => endpoint.Path == placeholderPath)], roleClaimValue, roleClaimType);

		// Assert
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

		// Act
		// The helper requests each endpoint in turn and checks its answer.
		await ShouldBeChallengedLikeAVisitorAsync(_testOnlyEndpoints.Factory,
			[.. endpoints.Where(endpoint => endpoint.Path == TestOnlyEndpointsStartupFilter.PolicyPath)],
			roleClaimValue, roleClaimType);

		// Assert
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
			ShouldHaveReachedTheEndpoint(actual, endpoint);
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

	[Theory]
	[InlineData(TestOnlyEndpointsStartupFilter.AlphaPattern, PlaceholderWord)]
	[InlineData(TestOnlyEndpointsStartupFilter.IntPattern, "1")]
	[InlineData(TestOnlyEndpointsStartupFilter.LongPattern, "1")]
	[InlineData(TestOnlyEndpointsStartupFilter.GuidPattern, PlaceholderGuid)]
	public async Task RequestAuthorizedEndpoints_ConstrainedRouteParameter_IsChallengedLikeAVisitor(string pattern,
		string placeholder)
	{
		// Arrange
		ArgumentNullException.ThrowIfNull(pattern);
		string placeholderPath = pattern[..pattern.IndexOf('{', StringComparison.Ordinal)] + placeholder;
		IReadOnlyList<MappedEndpoint> endpoints =
			[.. MappedEndpoints(_testOnlyEndpoints.Factory).Where(endpoint => endpoint.RequiresAuthorization)];
		endpoints.Select(endpoint => endpoint.Path).Should().Contain(placeholderPath,
			"the enumeration must fill the constrained route parameter with a value the constraint accepts");

		// Act
		// A placeholder the constraint rejects doesn't route to the endpoint, so it isn't challenged.
		await ShouldBeChallengedLikeAVisitorAsync(_testOnlyEndpoints.Factory,
			[.. endpoints.Where(endpoint => endpoint.Path == placeholderPath)], "Admin", null);

		// Assert
	}

	[Fact]
	public async Task ShouldHaveReachedTheEndpoint_UnnamedPostEndpoint_Fails()
	{
		// Arrange
		MappedEndpoint endpoint =
			MappedEndpointFor(GuardFailureRouteEndpoint(GuardFailureEndpointsStartupFilter.UnnamedPostPath));
		endpoint.Method.Should().Be(HttpMethods.Post);
		using HttpClient client = _guardFailureEndpoints.Factory.CreateClient(
			new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
		using HttpResponseMessage response = await SendAsync(client, endpoint, antiforgeryToken: null);
		response.StatusCode.Should().Be(HttpStatusCode.OK, "the endpoint must answer successfully");

		// Act
		Action act = () => ShouldHaveReachedTheEndpoint(response, endpoint);

		// Assert
		act.Should().Throw<Exception>()
			.Which.Message.Should().Contain($"POST {GuardFailureEndpointsStartupFilter.UnnamedPostPath}");
	}

	[Theory]
	[InlineData(ThemeEndpoints.Path, "/profile")]
	[InlineData(PaletteEndpoints.Path, "/profile")]
	[InlineData(AuthenticationEndpoints.LogoutPath, "/")]
	public async Task ShouldHaveReachedTheEndpoint_RefusedAntiforgeryToken_Fails(string path, string refusalLocation)
	{
		// Arrange
		MappedEndpoint endpoint = MappedEndpoints(_factory)
			.Single(endpoint => endpoint.Path == path && !HttpMethods.IsGet(endpoint.Method));
		WebApplicationFactoryClientOptions options = new() { AllowAutoRedirect = false };
		using HttpClient client = _factory.CreateClient(options);
		using HttpClient otherClient = _factory.CreateClient(options);
		// The client gets its own antiforgery cookie, then sends a token bound to the other client's cookie.
		await ScrapeAntiforgeryTokenAsync(client);
		string otherToken = await ScrapeAntiforgeryTokenAsync(otherClient);
		using HttpResponseMessage response = await SendAsync(client, endpoint, otherToken);
		response.StatusCode.Should()
			.Be(HttpStatusCode.Found, "{0} must answer a refused token with its refusal redirect", endpoint);
		(response.Headers.Location?.OriginalString).Should()
			.Be(refusalLocation, "{0} must redirect a refused token to its refusal location", endpoint);

		// Act
		Action act = () => ShouldHaveReachedTheEndpoint(response, endpoint);

		// Assert
		act.Should().Throw<Exception>("{0} must refuse a token bound to another client's cookie", endpoint);
	}

	[Theory]
	[InlineData(GuardFailureEndpointsStartupFilter.MinLengthPattern)]
	[InlineData(GuardFailureEndpointsStartupFilter.BoolPattern)]
	[InlineData(GuardFailureEndpointsStartupFilter.PolicyObjectPattern)]
	public void MappedEndpoint_UnknownRouteConstraint_FailsTheEnumeration(string pattern)
	{
		// Arrange
		RouteEndpoint routeEndpoint = GuardFailureRouteEndpoint(pattern);

		// Act
		Action act = () => MappedEndpointFor(routeEndpoint);

		// Assert
		act.Should().Throw<Exception>()
			.Which.Message.Should().Contain(pattern).And.Contain("constraint the test doesn't know");
	}

	[Fact]
	public void MappedEndpoint_CatchAllRouteParameter_FailsTheEnumeration()
	{
		// Arrange
		RouteEndpoint routeEndpoint = GuardFailureRouteEndpoint(GuardFailureEndpointsStartupFilter.CatchAllPattern);

		// Act
		Action act = () => MappedEndpointFor(routeEndpoint);

		// Assert
		act.Should().Throw<Exception>()
			.Which.Message.Should().Contain(GuardFailureEndpointsStartupFilter.CatchAllPattern)
			.And.Contain("catch-all");
	}

	private RouteEndpoint GuardFailureRouteEndpoint(string pattern) =>
		RouteEndpoints(_guardFailureEndpoints.Factory).Single(endpoint => endpoint.RoutePattern.RawText == pattern);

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
			default:
				// An answer alone can't show a new endpoint got past its own checks, so it must be named above.
				throw new InvalidOperationException(
					$"{endpoint} is an endpoint this check doesn't name: add a case for it that proves the request "
					+ "reached the endpoint.");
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
				// MapStaticAssets' Development-only {**path:file} fallback carries no StaticAssetDescriptor, so it's left
				// out by its pattern. Any other catch-all fails the enumeration in PlaceholderPath.
				.Where(endpoint => endpoint.RoutePattern.RawText != StaticAssetsFallbackPattern)
				.Select(MappedEndpointFor)
				// Distinct removes only exact duplicates of method, path and authorization, so two endpoints that differ
				// in any of these are each still requested.
				.Distinct(),
		];
	}

	/// <summary>
	///   One route endpoint as the test requests it: its method, its path with each route parameter filled, and whether
	///   it requires authorization. It fails for a route parameter the test can't fill.
	/// </summary>
	private static MappedEndpoint MappedEndpointFor(RouteEndpoint endpoint) =>
		new(
			MethodFor(endpoint),
			PlaceholderPath(endpoint),
			(endpoint.Metadata.GetMetadata<IAuthorizeData>() is not null
				|| endpoint.Metadata.GetMetadata<AuthorizationPolicy>() is not null)
			&& endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null);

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

	// A plain request can't leave a route parameter empty, so each one is filled with a value its constraint accepts.
	// An endpoint whose parameter the test can't fill fails the test instead of silently dropping out of the guard.
	private static string PlaceholderPath(RouteEndpoint endpoint)
	{
		RoutePattern pattern = endpoint.RoutePattern;

		return "/" + string.Join("/", pattern.PathSegments.Select(segment =>
			string.Concat(segment.Parts.Select(part => part switch
			{
				RoutePatternLiteralPart literal => literal.Content,
				RoutePatternSeparatorPart separator => separator.Content,
				RoutePatternParameterPart parameter => PlaceholderValue(endpoint, parameter),
				_ => throw new InvalidOperationException(
					$"{endpoint.DisplayName} ({pattern.RawText}) has a route part the test doesn't know."),
			}))));
	}

	private static string PlaceholderValue(RouteEndpoint endpoint, RoutePatternParameterPart parameter)
	{
		string description = $"{endpoint.DisplayName} ({endpoint.RoutePattern.RawText})";
		parameter.IsCatchAll.Should().BeFalse(
			"{0} has a catch-all route parameter, which the test can't fill with one placeholder", description);
		IReadOnlyList<RoutePatternParameterPolicyReference> policies =
			endpoint.RoutePattern.ParameterPolicies.TryGetValue(parameter.Name,
				out IReadOnlyList<RoutePatternParameterPolicyReference>? references)
				? references
				: [];
		string?[] values = [.. policies.Select(PlaceholderFor).Distinct()];
		values.Should().NotContainNulls(
			"{0} has a route parameter constraint the test doesn't know: give it a placeholder", description);
		values.Should().HaveCountLessThanOrEqualTo(1,
			"{0} has route parameter constraints that need different placeholders", description);

		// The checks above leave at most one value, and none of them null.
		return values.Length == 0 ? PlaceholderWord : values[0]!;
	}

	// The app maps every route from a string, so each constraint has Content. One given as a policy object has none
	// and fails the enumeration as a constraint the test doesn't know.
	private static string? PlaceholderFor(RoutePatternParameterPolicyReference policy) =>
		policy.Content switch
		{
			"alpha" => PlaceholderWord,
			"int" or "long" => "1",
			"guid" => PlaceholderGuid,
			_ => null,
		};

	private sealed record MappedEndpoint(string Method, string Path, bool RequiresAuthorization)
	{
		public override string ToString() => $"{Method} {Path}";
	}
}
