// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminSignOutTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Integration
// =============================================

using System.Globalization;
using System.Net;
using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using UI.Components.Features.Authentication;
using UI.Components.Features.Users;
using UI.Tests.Integration.Fixtures;

namespace UI.Tests.Integration.Components.Features.Users;

/// <summary>
///   Drives the app's real cookie scheme with a cookie for an Admin whose removal the request-time check would act on,
///   to show that signing out still ends both sessions while every other request keeps the check.
/// </summary>
public class AdminSignOutTests : IClassFixture<NoTestAuthWebApplicationFactory>
{
	private const string CookieName = ".AspNetCore.Cookies";

	private readonly NoTestAuthWebApplicationFactory _factory;

	public AdminSignOutTests(NoTestAuthWebApplicationFactory factory)
	{
		ArgumentNullException.ThrowIfNull(factory);

		_factory = factory;
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task PostLogout_AdminCookieWithRemoval_SignsOutOfCookieAndAuth0(bool removalRemembered)
	{
		// Arrange
		string userId = removalRemembered ? "auth0|removal-remembered" : "auth0|removal-found-on-this-request";
		await using WebApplicationFactory<Program> factory = WithRemovedAdminManagementApi();
		ClaimsPrincipal principal = CookieAdmin(userId);
		AuthenticationProperties properties = new();
		if (removalRemembered)
		{
			factory.Services.GetRequiredService<AdminRemovals>().Remember(userId);
			properties.Items[AdminSessionValidator.LastCheckItemKey] = factory.Services
				.GetRequiredService<TimeProvider>().GetUtcNow().ToString("O", CultureInfo.InvariantCulture);
		}

		await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
		AntiforgeryTokenSet tokens = factory.Services.GetRequiredService<IAntiforgery>()
			.GetTokens(new DefaultHttpContext { User = principal, RequestServices = scope.ServiceProvider });
		// The antiforgery options always name their cookie, so Name isn't null.
		string antiforgeryCookieName = factory.Services.GetRequiredService<IOptions<AntiforgeryOptions>>().Value
			.Cookie.Name!;
		using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
		using HttpRequestMessage request = new(HttpMethod.Post,
			new Uri(AuthenticationEndpoints.LogoutPath, UriKind.Relative));
		request.Headers.Add("Cookie",
			$"{CookieName}={ProtectTicket(factory, principal, properties)}; {antiforgeryCookieName}={tokens.CookieToken}");
		request.Content = new FormUrlEncodedContent([
			// GetTokens always issues a request token, so RequestToken isn't null.
			new KeyValuePair<string, string>("__RequestVerificationToken", tokens.RequestToken!),
		]);

		// Act
		HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Found);
		response.Headers.Location.Should().Be(new Uri(
			$"https://{UiWebApplicationFactory.PlaceholderDomain}/v2/logout" +
			$"?client_id={UiWebApplicationFactory.PlaceholderClientId}&returnTo=http%3A%2F%2Flocalhost%2F"));
		ShouldExpireTheCookie(response);
	}

	[Theory]
	[InlineData("GET", "/")]
	[InlineData("GET", AuthenticationEndpoints.LogoutPath)]
	[InlineData("HEAD", AuthenticationEndpoints.LogoutPath)]
	public async Task Request_AdminCookieWithRememberedRemovalOutsideLogoutPost_EndsCookieSession(string method,
		string path)
	{
		// Arrange
		const string userId = "auth0|removal-remembered";
		await using WebApplicationFactory<Program> factory = WithRemovedAdminManagementApi();
		factory.Services.GetRequiredService<AdminRemovals>().Remember(userId);
		AuthenticationProperties properties = new();
		properties.Items[AdminSessionValidator.LastCheckItemKey] = factory.Services
			.GetRequiredService<TimeProvider>().GetUtcNow().ToString("O", CultureInfo.InvariantCulture);
		using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
		using HttpRequestMessage request = new(new HttpMethod(method), new Uri(path, UriKind.Relative));
		request.Headers.Add("Cookie", $"{CookieName}={ProtectTicket(factory, CookieAdmin(userId), properties)}");

		// Act
		HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

		// Assert
		ShouldExpireTheCookie(response);
	}

	private WebApplicationFactory<Program> WithRemovedAdminManagementApi()
	{
		return _factory.WithWebHostBuilder(builder =>
			builder.ConfigureTestServices(services =>
				services.AddSingleton<IManagementApi>(new AdminRoleWithoutMembersManagementApi())));
	}

	private static string ProtectTicket(WebApplicationFactory<Program> factory, ClaimsPrincipal principal,
		AuthenticationProperties properties)
	{
		CookieAuthenticationOptions options = factory.Services
			.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
			.Get(CookieAuthenticationDefaults.AuthenticationScheme);

		return options.TicketDataFormat.Protect(
			new AuthenticationTicket(principal, properties, CookieAuthenticationDefaults.AuthenticationScheme));
	}

	private static void ShouldExpireTheCookie(HttpResponseMessage response)
	{
		response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? cookies).Should().BeTrue();
		cookies.Should().Contain(cookie => cookie.StartsWith($"{CookieName}=;", StringComparison.Ordinal) &&
			cookie.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase));
	}

	// As a real cookie stores it: the Roles sit under the default Auth0 role claim type, not ClaimTypes.Role.
	private static ClaimsPrincipal CookieAdmin(string userId)
	{
		return new ClaimsPrincipal(new ClaimsIdentity(
			[
				new Claim(ClaimTypes.NameIdentifier, userId),
				new Claim(Auth0Options.DefaultRoleClaimType, ApplicationConstants.AdminRole),
			],
			CookieAuthenticationDefaults.AuthenticationScheme));
	}

	// This project has no mocking library, so the substitute is written by hand: the Tenant's Admin Role exists but
	// has no members, and the signed-in Admin holds no Roles, as after they were removed from it.
	private sealed class AdminRoleWithoutMembersManagementApi : IManagementApi
	{
		public Task<Result<IReadOnlyList<UserSummary>>> ListUsersAsync(CancellationToken cancellationToken)
		{
			return Task.FromResult(Result.Ok<IReadOnlyList<UserSummary>>([]));
		}

		public Task<Result<IReadOnlyList<RoleSummary>>> ListRolesAsync(CancellationToken cancellationToken)
		{
			return Task.FromResult(Result.Ok<IReadOnlyList<RoleSummary>>(
				[new RoleSummary("rol_admin", ApplicationConstants.AdminRole)]));
		}

		public Task<Result<IReadOnlyList<UserSummary>>> ListRoleMembersAsync(string roleId,
			CancellationToken cancellationToken)
		{
			return Task.FromResult(Result.Ok<IReadOnlyList<UserSummary>>([]));
		}

		public Task<Result<IReadOnlyList<RoleSummary>>> ListUserRolesAsync(string userId,
			CancellationToken cancellationToken)
		{
			return Task.FromResult(Result.Ok<IReadOnlyList<RoleSummary>>([]));
		}

		public Task<Result> AssignRoleAsync(string userId, string roleId, CancellationToken cancellationToken)
		{
			throw new InvalidOperationException("This test doesn't change Roles.");
		}

		public Task<Result> RemoveRoleAsync(string userId, string roleId, CancellationToken cancellationToken)
		{
			throw new InvalidOperationException("This test doesn't change Roles.");
		}
	}
}
