// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ManagementSettingsForwardingTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  AppHost.Tests.Integration
// =============================================

using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;
using Aspire.Hosting.Testing;

using Domain.Constants;

using Microsoft.Extensions.DependencyInjection;

namespace AppHost.Tests.Integration;

public class ManagementSettingsForwardingTests
{
	[Theory]
	[InlineData("https://custom-audience.example/")]
	[InlineData(null)]
	public async Task WebApp_ManagementSettingsConfigured_ReceivesThemAndAudienceOnlyWhenSet(string? audience)
	{
		// Arrange
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		await using IDistributedApplicationTestingBuilder builder = await DistributedApplicationTestingBuilder
			.CreateAsync<global::Projects.AppHost>([$"--Auth0:Management:Audience={audience}"], cancellationToken);
		builder.Configuration["Auth0:Domain"] = "auth0.placeholder.invalid";
		builder.Configuration["Auth0:ClientId"] = "placeholder-client-id";
		builder.Configuration["Auth0:ClientSecret"] = "placeholder-client-secret";
		builder.Configuration["Auth0:Management:Domain"] = "management.forwarded.invalid";
		builder.Configuration["Auth0:Management:ClientId"] = "forwarded-management-client-id";
		builder.Configuration["Auth0:Management:ClientSecret"] = "forwarded-management-client-secret";

		// Act
		Dictionary<string, string> environment = await GetWebAppEnvironmentAsync(builder, cancellationToken);

		// Assert
		environment.Should().Contain("Auth0__Management__Domain", "management.forwarded.invalid")
			.And.Contain("Auth0__Management__ClientId", "forwarded-management-client-id")
			.And.Contain("Auth0__Management__ClientSecret", "forwarded-management-client-secret");
		if (audience is null)
		{
			environment.Should().NotContainKey("Auth0__Management__Audience");
		}
		else
		{
			environment.Should().Contain("Auth0__Management__Audience", audience);
		}
	}

	[Fact]
	public async Task ManagementClientSecretParameter_Always_IsSecret()
	{
		// Arrange
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		await using IDistributedApplicationTestingBuilder builder =
			await DistributedApplicationTestingBuilder.CreateAsync<global::Projects.AppHost>([], cancellationToken);

		// Act
		ParameterResource? parameter = builder.Resources.OfType<ParameterResource>()
			.SingleOrDefault(resource => resource.Name == "auth0-management-client-secret");

		// Assert
		parameter.Should().NotBeNull();
		parameter!.Secret.Should().BeTrue();
	}

	private static async Task<Dictionary<string, string>> GetWebAppEnvironmentAsync(
		IDistributedApplicationTestingBuilder builder, CancellationToken cancellationToken)
	{
		// Building, without starting, gives the execution context the configuration builder resolves values with.
		await using DistributedApplication application = await builder.BuildAsync(cancellationToken);
		DotnetProjectResource webApp = application.Services.GetRequiredService<DistributedApplicationModel>().Resources
			.OfType<DotnetProjectResource>()
			.Single(resource => resource.Name == ApplicationConstants.Website);
		IExecutionConfigurationResult configuration = await ExecutionConfigurationBuilder.Create(webApp)
			.WithEnvironmentVariablesConfig()
			.BuildAsync(application.Services.GetRequiredService<DistributedApplicationExecutionContext>(),
				cancellationToken: cancellationToken);

		return configuration.EnvironmentVariables.ToDictionary(variable => variable.Key, variable => variable.Value);
	}
}
