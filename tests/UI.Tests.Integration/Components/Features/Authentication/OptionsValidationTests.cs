// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     OptionsValidationTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

using Auth0.AspNetCore.Authentication;

using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

using UI.Components.Features.Authentication;
using UI.Tests.Integration.Fixtures;

namespace UI.Tests.Integration.Components.Features.Authentication;

// These run the startup validation the host runs for ValidateOnStart (IAsyncStartupValidator) on the feature's own
// registration, rather than starting the app through WebApplicationFactory. A start that fails there races: the app's
// entry point throws and disposes its host while the factory's deferred host still reads that host's services, so the
// test sometimes saw an ObjectDisposedException in place of the validation error.
public class OptionsValidationTests
{
	[Theory]
	[InlineData("Auth0:Domain")]
	[InlineData("Auth0:ClientId")]
	[InlineData("Auth0:ClientSecret")]
	public async Task ValidateOnStart_MissingRequiredAuth0Setting_ThrowsOptionsValidationExceptionNamingTheSetting(string key)
	{
		// Arrange
		using ServiceProvider provider = ServicesWith(key, string.Empty);
		IAsyncStartupValidator validator = provider.GetRequiredService<IAsyncStartupValidator>();

		// Act
		Func<Task> act = () => validator.ValidateAsync(TestContext.Current.CancellationToken);

		// Assert
		await act.Should().ThrowAsync<OptionsValidationException>().WithMessage($"*{key}*");
	}

	[Fact]
	public async Task ValidateOnStart_WhitespaceClientSecret_ThrowsOptionsValidationExceptionNamingTheSetting()
	{
		// Arrange
		using ServiceProvider provider = ServicesWith("Auth0:ClientSecret", "   ");
		IAsyncStartupValidator validator = provider.GetRequiredService<IAsyncStartupValidator>();

		// Act
		Func<Task> act = () => validator.ValidateAsync(TestContext.Current.CancellationToken);

		// Assert
		await act.Should().ThrowAsync<OptionsValidationException>().WithMessage("*Auth0:ClientSecret*");
	}

	[Theory]
	[InlineData("https://my-tenant.us.auth0.com")]
	[InlineData("my-tenant.us.auth0.com/")]
	[InlineData("my-tenant")]
	public async Task ValidateOnStart_Auth0DomainThatIsNotAHost_ThrowsOptionsValidationExceptionNamingTheSetting(string domain)
	{
		// Arrange
		using ServiceProvider provider = ServicesWith("Auth0:Domain", domain);
		IAsyncStartupValidator validator = provider.GetRequiredService<IAsyncStartupValidator>();

		// Act
		Func<Task> act = () => validator.ValidateAsync(TestContext.Current.CancellationToken);

		// Assert
		await act.Should().ThrowAsync<OptionsValidationException>().WithMessage("*Auth0:Domain*");
	}

	[Fact]
	public async Task ValidateOnStart_EveryAuth0SettingValid_DoesNotThrow()
	{
		// Arrange
		using ServiceProvider provider = ServicesWith("Auth0:Domain", UiWebApplicationFactory.PlaceholderDomain);
		IAsyncStartupValidator validator = provider.GetRequiredService<IAsyncStartupValidator>();

		// Act
		Func<Task> act = () => validator.ValidateAsync(TestContext.Current.CancellationToken);

		// Assert
		await act.Should().NotThrowAsync();
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	public void AddAuthenticationFeature_MissingClientSecret_KeepsSdkDefaultResponseTypeRatherThanCode(string? clientSecret)
	{
		// Arrange
		using ServiceProvider provider = ServicesWith("Auth0:ClientSecret", clientSecret);
		IOptionsMonitor<OpenIdConnectOptions> monitor = provider.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>();

		// Act
		OpenIdConnectOptions options = monitor.Get(Auth0Constants.AuthenticationScheme);

		// Assert
		options.ResponseType.Should().Be(OpenIdConnectResponseType.IdToken);
	}

	[Theory]
	[InlineData(null, "https://auth0-management-app/roles")]
	[InlineData("https://custom/roles", "https://custom/roles")]
	public void AddAuthenticationFeature_RoleClaimTypeSetting_BindsConfiguredValueOrAuth0ManagementAppDefault(
		string? roleClaimType, string expected)
	{
		// Arrange
		using ServiceProvider provider = ServicesWith("Auth0:RoleClaimType", roleClaimType);

		// Act
		Auth0Options options = provider.GetRequiredService<IOptions<Auth0Options>>().Value;

		// Assert
		options.RoleClaimType.Should().Be(expected);
	}

	// The feature registered over the factory's placeholder Auth0 settings, with one of them replaced, or left unset
	// when the value is null.
	private static ServiceProvider ServicesWith(string key, string? value)
	{
		Dictionary<string, string?> settings = new()
		{
			["Auth0:Domain"] = UiWebApplicationFactory.PlaceholderDomain,
			["Auth0:ClientId"] = UiWebApplicationFactory.PlaceholderClientId,
			["Auth0:ClientSecret"] = UiWebApplicationFactory.PlaceholderClientSecret,
			[key] = value,
		};
		if (value is null)
		{
			settings.Remove(key);
		}

		IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
		ServiceCollection services = new();
		services.AddSingleton(configuration);
		services.AddAuthenticationFeature(configuration);

		return services.BuildServiceProvider();
	}
}
