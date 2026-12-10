// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminRevalidationOptionsValidationTests.cs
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

// As ManagementApiOptionsValidationTests does, these run the host's startup validation (IAsyncStartupValidator) on the
// feature's own registration rather than starting the app.
public class AdminRevalidationOptionsValidationTests
{
	private const string IntervalKey = "AdminRevalidation:Interval";

	[Theory]
	[InlineData(null, false)]
	[InlineData("00:00:00", true)]
	[InlineData("00:00:59", true)]
	[InlineData("00:01:00", false)]
	[InlineData("00:10:00", false)]
	[InlineData("00:30:00", false)]
	[InlineData("00:30:01", true)]
	[InlineData("01:00:00", true)]
	[InlineData("-00:05:00", true)]
	public async Task ValidateOnStart_AdminRevalidationInterval_ThrowsOnlyOutsideOneToThirtyMinutes(string? interval,
		bool throws)
	{
		// Arrange
		using ServiceProvider provider = ServicesWith(interval);
		IAsyncStartupValidator validator = provider.GetRequiredService<IAsyncStartupValidator>();

		// Act
		Func<Task> act = () => validator.ValidateAsync(TestContext.Current.CancellationToken);

		// Assert
		if (throws)
		{
			await act.Should().ThrowAsync<OptionsValidationException>().WithMessage($"*{IntervalKey}*");
		}
		else
		{
			await act.Should().NotThrowAsync();
		}
	}

	// The Users feature over the factory's placeholder Management settings, with the interval set, or left unset when
	// it's null.
	private static ServiceProvider ServicesWith(string? interval)
	{
		Dictionary<string, string?> settings = new()
		{
			["Auth0:Management:Domain"] = UiWebApplicationFactory.PlaceholderManagementDomain,
			["Auth0:Management:ClientId"] = UiWebApplicationFactory.PlaceholderManagementClientId,
			["Auth0:Management:ClientSecret"] = UiWebApplicationFactory.PlaceholderManagementClientSecret,
		};
		if (interval is not null)
		{
			settings[IntervalKey] = interval;
		}

		IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
		ServiceCollection services = new();
		services.AddSingleton(configuration);
		services.AddUsersFeature(configuration);

		return services.BuildServiceProvider();
	}
}
