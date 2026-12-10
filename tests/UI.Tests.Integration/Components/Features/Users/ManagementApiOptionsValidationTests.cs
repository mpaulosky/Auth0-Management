// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ManagementApiOptionsValidationTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using UI.Components.Features.Users;
using UI.Tests.Integration.Fixtures;

namespace UI.Tests.Integration.Components.Features.Users;

// As OptionsValidationTests does for sign-in, these run the host's startup validation (IAsyncStartupValidator) on the
// feature's own registration rather than starting the app, which races when the start fails.
public class ManagementApiOptionsValidationTests
{
	[Theory]
	[InlineData("Auth0:Management:Domain", null)]
	[InlineData("Auth0:Management:Domain", "")]
	[InlineData("Auth0:Management:Domain", "   ")]
	[InlineData("Auth0:Management:Domain", "https://my-tenant.us.auth0.com")]
	[InlineData("Auth0:Management:Domain", "my-tenant.us.auth0.com/")]
	[InlineData("Auth0:Management:Domain", "my-tenant")]
	[InlineData("Auth0:Management:ClientId", null)]
	[InlineData("Auth0:Management:ClientId", "")]
	[InlineData("Auth0:Management:ClientId", "   ")]
	[InlineData("Auth0:Management:ClientSecret", null)]
	[InlineData("Auth0:Management:ClientSecret", "")]
	[InlineData("Auth0:Management:ClientSecret", "   ")]
	public async Task ValidateOnStart_MissingOrInvalidManagementSetting_ThrowsOptionsValidationExceptionNamingTheSetting(
		string key, string? value)
	{
		// Arrange
		using ServiceProvider provider = ServicesWith(key, value);
		IAsyncStartupValidator validator = provider.GetRequiredService<IAsyncStartupValidator>();

		// Act
		Func<Task> act = () => validator.ValidateAsync(TestContext.Current.CancellationToken);

		// Assert
		await act.Should().ThrowAsync<OptionsValidationException>().WithMessage($"*{key}*");
	}

	[Fact]
	public async Task ValidateOnStart_RequiredManagementSettingsWithoutAudience_DoesNotThrow()
	{
		// Arrange
		using ServiceProvider provider = ServicesWith("Auth0:Management:Audience", null);
		IAsyncStartupValidator validator = provider.GetRequiredService<IAsyncStartupValidator>();

		// Act
		Func<Task> act = () => validator.ValidateAsync(TestContext.Current.CancellationToken);

		// Assert
		await act.Should().NotThrowAsync();
	}

	// The Users feature over every sign-in setting and the factory's placeholder Management settings, with one of them
	// replaced, or left unset when the value is null. The sign-in settings are all present, so a Management setting
	// that's missing can't be filled from them.
	private static ServiceProvider ServicesWith(string key, string? value)
	{
		Dictionary<string, string?> settings = new()
		{
			["Auth0:Domain"] = UiWebApplicationFactory.PlaceholderDomain,
			["Auth0:ClientId"] = UiWebApplicationFactory.PlaceholderClientId,
			["Auth0:ClientSecret"] = UiWebApplicationFactory.PlaceholderClientSecret,
			["Auth0:Management:Domain"] = UiWebApplicationFactory.PlaceholderManagementDomain,
			["Auth0:Management:ClientId"] = UiWebApplicationFactory.PlaceholderManagementClientId,
			["Auth0:Management:ClientSecret"] = UiWebApplicationFactory.PlaceholderManagementClientSecret,
			[key] = value,
		};
		if (value is null)
		{
			settings.Remove(key);
		}

		IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
		ServiceCollection services = new();
		services.AddSingleton(configuration);
		services.AddUsersFeature(configuration);

		return services.BuildServiceProvider();
	}
}
