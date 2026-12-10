// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminSessionEventsTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using UI.Components.Features.Authentication;
using UI.Components.Features.Users;
using UI.InMemory;
using UI.Security;

namespace UI.Tests.Unit.Components.Features.Users;

public class AdminSessionEventsTests
{
	private const string AdminUserId = "auth0|ada";

	private static readonly DateTimeOffset s_now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

	// Ada holds only Viewer in the Tenant.
	private readonly InMemoryTenant _tenant = new InMemoryTenant()
		.AddUser(new UserSummary(AdminUserId, "Ada Lovelace", "ada@example.com"))
		.AddRole(new RoleSummary("rol_admin", ApplicationConstants.AdminRole))
		.AddRole(new RoleSummary("rol_viewer", "Viewer"))
		.AddMember("rol_viewer", AdminUserId);

	private readonly IAuthenticationService _authenticationService = Substitute.For<IAuthenticationService>();
	private readonly FixedTimeProvider _timeProvider = new(s_now);

	[Fact]
	public async Task WrapCookieEvents_SignOutEndpointRequest_SkipsAdminCheck()
	{
		// Arrange
		// The Admin no longer holds the Admin Role in the Tenant, and the cookie has no recorded check, so the check is
		// due and would end the session if it ran.
		bool earlierHandlerRan = false;
		CookieAuthenticationEvents events = new()
		{
			OnValidatePrincipal = _ =>
			{
				earlierHandlerRan = true;

				return Task.CompletedTask;
			},
		};
		DefaultHttpContext httpContext = CreateHttpContext(withValidator: true);
		httpContext.SetEndpoint(new Endpoint(null,
			new EndpointMetadataCollection(new SignOutEndpointMetadata()), "sign-out"));
		ClaimsPrincipal principal = CookieAdmin();
		CookieValidatePrincipalContext context = new(httpContext, CookieScheme(), new CookieAuthenticationOptions(),
			new AuthenticationTicket(principal, CookieAuthenticationDefaults.AuthenticationScheme));
		AdminSessionEvents.WrapCookieEvents(events);

		// Act
		await events.OnValidatePrincipal(context);

		// Assert
		earlierHandlerRan.Should().BeTrue();
		context.Principal.Should().BeSameAs(principal);
		_tenant.Calls.Should().BeEmpty();
		await _authenticationService.DidNotReceiveWithAnyArgs().SignOutAsync(default!, default, default);
	}

	[Fact]
	public async Task WrapCookieEvents_EarlierHandlerLeavesNoPrincipal_SkipsAdminCheck()
	{
		// Arrange
		bool earlierHandlerRan = false;
		CookieAuthenticationEvents events = new()
		{
			OnValidatePrincipal = context =>
			{
				earlierHandlerRan = true;
				context.RejectPrincipal();

				return Task.CompletedTask;
			},
		};

		// No AdminSessionValidator is registered, so resolving one would throw.
		CookieValidatePrincipalContext context = new(CreateHttpContext(withValidator: false), CookieScheme(),
			new CookieAuthenticationOptions(),
			new AuthenticationTicket(CookieAdmin(), CookieAuthenticationDefaults.AuthenticationScheme));
		AdminSessionEvents.WrapCookieEvents(events);

		// Act
		Func<Task> act = () => events.OnValidatePrincipal(context);

		// Assert
		await act.Should().NotThrowAsync();
		earlierHandlerRan.Should().BeTrue();
		context.Principal.Should().BeNull();
		_tenant.Calls.Should().BeEmpty();
	}

	[Fact]
	public async Task WrapOpenIdConnectEvents_EarlierHandlerFailsToken_RecordsNoIssueTime()
	{
		// Arrange
		bool earlierHandlerRan = false;
		OpenIdConnectEvents events = new()
		{
			OnTokenValidated = context =>
			{
				earlierHandlerRan = true;
				context.Fail("The SDK rejected the ID token.");

				return Task.CompletedTask;
			},
		};
		AuthenticationProperties properties = new();
		TokenValidatedContext context = new(CreateHttpContext(withValidator: true),
			new AuthenticationScheme("Auth0", null, typeof(OpenIdConnectHandler)), new OpenIdConnectOptions(),
			CookieAdmin(), properties)
		{
			SecurityToken = IdToken(s_now - TimeSpan.FromSeconds(5)),
		};
		AdminSessionEvents.WrapOpenIdConnectEvents(events);

		// Act
		await events.OnTokenValidated(context);

		// Assert
		earlierHandlerRan.Should().BeTrue();
		context.Result.Should().NotBeNull();
		context.Result.Failure.Should().NotBeNull();
		properties.Items.Should().NotContainKey(AdminSessionValidator.IdTokenIssuedItemKey);
	}

	// An ID token as the OIDC handler validated it, with a readable iat.
	private static JwtSecurityToken IdToken(DateTimeOffset issuedAt)
	{
		return new JwtSecurityToken(new JwtHeader(), new JwtPayload(
		[
			new Claim(JwtRegisteredClaimNames.Sub, AdminUserId),
			new Claim(JwtRegisteredClaimNames.Iat,
				issuedAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64),
		]));
	}

	// A cookie's principal carries its Roles under the Auth0 role claim type, as the sign-in stored them.
	private static ClaimsPrincipal CookieAdmin()
	{
		return new ClaimsPrincipal(new ClaimsIdentity(
			[
				new Claim(ClaimTypes.NameIdentifier, AdminUserId),
				new Claim(Auth0Options.DefaultRoleClaimType, ApplicationConstants.AdminRole),
			],
			CookieAuthenticationDefaults.AuthenticationScheme));
	}

	private static AuthenticationScheme CookieScheme()
	{
		return new AuthenticationScheme(CookieAuthenticationDefaults.AuthenticationScheme, null,
			typeof(CookieAuthenticationHandler));
	}

	private DefaultHttpContext CreateHttpContext(bool withValidator)
	{
		ServiceCollection services = new();
		services.AddSingleton(_authenticationService);
		if (withValidator)
		{
			services.AddSingleton(CreateValidator());
		}

		return new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
	}

	private AdminSessionValidator CreateValidator()
	{
		AdminRemovals removals = new(_timeProvider);
		AdminAccess access = new(_tenant, removals, NullLogger<AdminAccess>.Instance);

		return new AdminSessionValidator(access, removals,
			new RoleClaimsTransformation(Options.Create(new Auth0Options())), _timeProvider,
			Options.Create(new AdminRevalidationOptions { Interval = TimeSpan.FromMinutes(10) }));
	}

	// The repo has no FakeTimeProvider package, so the clock is a TimeProvider fixed at one time.
	private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
	{
		public override DateTimeOffset GetUtcNow() => now;
	}
}
