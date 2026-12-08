// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminSessionRevalidationTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Integration
// =============================================

using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

using Auth0.AspNetCore.Authentication;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using UI.Components.Features.Authentication;
using UI.Components.Features.Users;
using UI.Tests.Integration.Fixtures;

namespace UI.Tests.Integration.Components.Features.Users;

public class AdminSessionRevalidationTests : IClassFixture<UiWebApplicationFactory>
{
	private readonly UiWebApplicationFactory _factory;

	public AdminSessionRevalidationTests(UiWebApplicationFactory factory)
	{
		ArgumentNullException.ThrowIfNull(factory);

		_factory = factory;
	}

	[Fact]
	public async Task CookieValidatePrincipal_AdminRemovedInTenant_RejectsPrincipal()
	{
		// Arrange
		await using WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
			builder.ConfigureTestServices(services =>
				services.AddSingleton<IManagementApi>(new AdminRoleWithoutMembersManagementApi())));
		await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
		CookieAuthenticationOptions options = factory.Services
			.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
			.Get(CookieAuthenticationDefaults.AuthenticationScheme);
		DefaultHttpContext httpContext = new() { RequestServices = scope.ServiceProvider };
		CookieValidatePrincipalContext context = new(httpContext, await CookieSchemeAsync(factory), options,
			new AuthenticationTicket(CookieAdmin("auth0|removed"), CookieAuthenticationDefaults.AuthenticationScheme));

		// Act
		await options.Events.ValidatePrincipal(context);

		// Assert
		context.Principal.Should().BeNull();
	}

	[Fact]
	public async Task CookieSigningIn_RemovalRemembered_KeepsRemovalAndRecordsSignIn()
	{
		// Arrange
		const string userId = "auth0|signing-in";
		await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
		AdminRemovals removals = _factory.Services.GetRequiredService<AdminRemovals>();
		removals.Remember(userId);
		CookieAuthenticationOptions options = _factory.Services
			.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
			.Get(CookieAuthenticationDefaults.AuthenticationScheme);
		DefaultHttpContext httpContext = new() { RequestServices = scope.ServiceProvider };
		AuthenticationProperties properties = new();
		properties.Items[AdminSessionValidator.IdTokenIssuedItemKey] = _factory.Services
			.GetRequiredService<TimeProvider>().GetUtcNow().ToString("O", CultureInfo.InvariantCulture);
		CookieSigningInContext context = new(httpContext, await CookieSchemeAsync(_factory), options,
			CookieAdmin(userId), properties, new CookieOptions());

		// Act
		await options.Events.SigningIn(context);

		// Assert
		removals.Contains(userId).Should().BeTrue();
		context.Properties.Items.Should().ContainKey(AdminSessionValidator.SignedInItemKey);
	}

	// A token the SDK rejects shows the handler already set on OnTokenValidated, the Auth0 SDK's, runs first: only the
	// SDK's own ID token checks fail a token without a subject, and the issue time is recorded only after they pass. The
	// OIDC handler, not this event, checks the signature, issuer, audience and expiry.
	[Fact]
	public async Task Auth0TokenValidated_TokenSdkRejects_RecordsNoIssueTime()
	{
		// Arrange
		await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
		(TokenValidatedContext context, OpenIdConnectOptions options, _) =
			await TokenValidatedContextAsync(scope.ServiceProvider, null);

		// Act
		await options.Events.TokenValidated(context);

		// Assert
		(context.Result?.Failure).Should().NotBeNull();
		context.Properties!.Items.Should().NotContainKey(AdminSessionValidator.IdTokenIssuedItemKey);
	}

	[Fact]
	public async Task Auth0TokenValidated_TokenSdkAccepts_RecordsIssueTime()
	{
		// Arrange
		await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
		(TokenValidatedContext context, OpenIdConnectOptions options, DateTimeOffset issuedAt) =
			await TokenValidatedContextAsync(scope.ServiceProvider, "auth0|token-validated");

		// Act
		await options.Events.TokenValidated(context);

		// Assert
		(context.Result?.Failure).Should().BeNull();
		context.Properties!.Items.Should().Contain(AdminSessionValidator.IdTokenIssuedItemKey,
			issuedAt.ToString("O", CultureInfo.InvariantCulture));
	}

	// An ID token built from the factory's Auth0 settings, so only the subject decides whether the SDK's checks pass.
	private async Task<(TokenValidatedContext Context, OpenIdConnectOptions Options, DateTimeOffset IssuedAt)>
		TokenValidatedContextAsync(IServiceProvider requestServices, string? subject)
	{
		DateTimeOffset now = _factory.Services.GetRequiredService<TimeProvider>().GetUtcNow();
		DateTimeOffset issuedAt = DateTimeOffset.FromUnixTimeSeconds(now.ToUnixTimeSeconds());
		OpenIdConnectOptions options = _factory.Services
			.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
			.Get(Auth0Constants.AuthenticationScheme);
		AuthenticationScheme? scheme = await _factory.Services.GetRequiredService<IAuthenticationSchemeProvider>()
			.GetSchemeAsync(Auth0Constants.AuthenticationScheme);
		scheme.Should().NotBeNull();
		DefaultHttpContext httpContext = new() { RequestServices = requestServices };
		List<Claim> claims =
		[
			new Claim(JwtRegisteredClaimNames.Iat, issuedAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
				ClaimValueTypes.Integer64),
		];
		if (subject is not null)
		{
			claims.Add(new Claim(JwtRegisteredClaimNames.Sub, subject));
		}

		TokenValidatedContext context = new(httpContext, scheme!, options, // Asserted above.
			CookieAdmin("auth0|token-validated"), new AuthenticationProperties())
		{
			SecurityToken = new JwtSecurityToken(
				$"https://{UiWebApplicationFactory.PlaceholderDomain}/",
				UiWebApplicationFactory.PlaceholderClientId,
				claims,
				expires: now.UtcDateTime.AddHours(1)),
		};

		return (context, options, issuedAt);
	}

	private static async Task<AuthenticationScheme> CookieSchemeAsync(WebApplicationFactory<Program> factory)
	{
		AuthenticationScheme? scheme = await factory.Services.GetRequiredService<IAuthenticationSchemeProvider>()
			.GetSchemeAsync(CookieAuthenticationDefaults.AuthenticationScheme);
		scheme.Should().NotBeNull();

		return scheme!; // Asserted above.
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
