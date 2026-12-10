// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     InMemoryHostTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.InMemory.Tests.Unit
// =============================================

using System.Security.Claims;
using System.Text.Encodings.Web;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using UI.Components.Features.Authentication;

namespace UI.InMemory.Tests.Unit;

public sealed class InMemoryHostTests
{
	private const string SchemeName = "Header";
	private const string UserHeader = "X-User";
	private const string RoleHeader = "X-Role";

	[Fact]
	public void Settings_NameBothAuth0ApplicationsOnDomainsThatNeverResolve()
	{
		// Arrange
		// Act
		IReadOnlyDictionary<string, string> settings = InMemoryHost.Settings;

		// Assert
		settings.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["Auth0:Domain"] = InMemoryHost.Domain,
			["Auth0:ClientId"] = InMemoryHost.ClientId,
			["Auth0:ClientSecret"] = InMemoryHost.ClientSecret,
			["Auth0:RoleClaimType"] = Auth0Options.DefaultRoleClaimType,
			["Auth0:Management:Domain"] = InMemoryHost.ManagementDomain,
			["Auth0:Management:ClientId"] = InMemoryHost.ManagementClientId,
			["Auth0:Management:ClientSecret"] = InMemoryHost.ManagementClientSecret,
		});
		InMemoryHost.Domain.Should().EndWith(".invalid");
		InMemoryHost.ManagementDomain.Should().EndWith(".invalid").And.NotBe(InMemoryHost.Domain);
	}

	[Fact]
	public void UseInMemoryAuth0Settings_SetsEverySetting()
	{
		// Arrange
		WebApplicationBuilder builder = WebApplication.CreateBuilder();

		// Act
		builder.WebHost.UseInMemoryAuth0Settings();

		// Assert
		foreach ((string key, string value) in InMemoryHost.Settings)
		{
			builder.WebHost.GetSetting(key).Should().Be(value, key);
		}
	}

	[Fact]
	public void AddInMemorySignIn_AnotherDefaultSetFirst_MakesItsSchemeTheDefault()
	{
		// Arrange
		ServiceCollection services = new();
		services.AddAuthentication(options => options.DefaultAuthenticateScheme = "Other");

		// Act
		services.AddInMemorySignIn<HeaderSignInHandler>(SchemeName);

		// Assert
		using ServiceProvider provider = services.BuildServiceProvider();
		provider.GetRequiredService<IOptions<AuthenticationOptions>>().Value.DefaultAuthenticateScheme
			.Should().Be(SchemeName);
	}

	[Fact]
	public async Task SignInHandler_SignedInUser_BuildsThePrincipalTheAuth0SignInWould()
	{
		// Arrange
		await using ServiceProvider provider = SignInServices();
		DefaultHttpContext context = Request(provider, "auth0|ada", "Admin", "Editor");

		// Act
		AuthenticateResult result = await context.AuthenticateAsync();

		// Assert
		result.Succeeded.Should().BeTrue();
		ClaimsPrincipal principal = result.Principal!;
		principal.Identity!.AuthenticationType.Should().Be(SchemeName);
		principal.Identity.Name.Should().Be("Name of auth0|ada");
		principal.Claims.Select(claim => (claim.Type, claim.Value)).Should().Equal(
			(ClaimTypes.NameIdentifier, "auth0|ada"),
			("name", "Name of auth0|ada"),
			(Auth0Options.DefaultRoleClaimType, "Admin"),
			(Auth0Options.DefaultRoleClaimType, "Editor"));
	}

	[Fact]
	public async Task SignInHandler_EmptyRoleClaimValue_LeavesItOut()
	{
		// Arrange
		await using ServiceProvider provider = SignInServices();
		DefaultHttpContext context = Request(provider, "auth0|ada", "", "Admin");

		// Act
		AuthenticateResult result = await context.AuthenticateAsync();

		// Assert
		result.Principal!.FindAll(Auth0Options.DefaultRoleClaimType).Select(claim => claim.Value)
			.Should().Equal("Admin");
	}

	[Fact]
	public async Task SignInHandler_NoUser_ReturnsNoResult()
	{
		// Arrange
		await using ServiceProvider provider = SignInServices();
		DefaultHttpContext context = Request(provider, null);

		// Act
		AuthenticateResult result = await context.AuthenticateAsync();

		// Assert
		result.None.Should().BeTrue();
	}

	private static ServiceProvider SignInServices()
	{
		ServiceCollection services = new();
		services.AddLogging();
		services.AddInMemorySignIn<HeaderSignInHandler>(SchemeName);

		return services.BuildServiceProvider();
	}

	private static DefaultHttpContext Request(IServiceProvider services, string? user, params string[] roles)
	{
		DefaultHttpContext context = new() { RequestServices = services };
		if (user is not null)
		{
			context.Request.Headers[UserHeader] = user;
		}

		context.Request.Headers[RoleHeader] = roles;

		return context;
	}

	// Where this test's identity comes from: the headers, as the integration tests' handler reads them.
#pragma warning disable CA1812 // Created by the authentication system.
	private sealed class HeaderSignInHandler(
		IOptionsMonitor<AuthenticationSchemeOptions> options,
		ILoggerFactory logger,
		UrlEncoder encoder) : InMemorySignInHandler(options, logger, encoder)
#pragma warning restore CA1812
	{
		protected override InMemoryUser? FindUser()
		{
			string? user = Request.Headers[UserHeader];

			return user is null
				? null
				: new InMemoryUser(user, $"Name of {user}", Auth0Options.DefaultRoleClaimType,
					[.. Request.Headers[RoleHeader].OfType<string>()]);
		}
	}
}
