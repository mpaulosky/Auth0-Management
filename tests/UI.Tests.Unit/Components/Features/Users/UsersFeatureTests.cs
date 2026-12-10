// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersFeatureTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using FluentValidation;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using UI.Components.Features.Users;
using UI.InMemory;

namespace UI.Tests.Unit.Components.Features.Users;

public sealed class UsersFeatureTests
{
	[Theory]
	[InlineData(typeof(UsersAndRolesCache), ServiceLifetime.Singleton)]
	[InlineData(typeof(GetUsersHandler), ServiceLifetime.Scoped)]
	[InlineData(typeof(IValidator<ChangeRoleCommand>), ServiceLifetime.Singleton)]
	[InlineData(typeof(ChangeRoleHandler), ServiceLifetime.Scoped)]
	[InlineData(typeof(AdminAccess), ServiceLifetime.Singleton)]
	[InlineData(typeof(TimeProvider), ServiceLifetime.Singleton)]
	[InlineData(typeof(UsersListModel), ServiceLifetime.Transient)]
	public void AddUsersPage_EmptyServices_RegistersThePagesServiceWithItsLifetime(Type service, ServiceLifetime lifetime)
	{
		// Arrange
		ServiceCollection services = new();

		// Act
		services.AddUsersPage();

		// Assert
		services.Should().ContainSingle(descriptor => descriptor.ServiceType == service)
			.Which.Lifetime.Should().Be(lifetime);
	}

	[Theory]
	[InlineData(typeof(UsersAndRolesCache), ServiceLifetime.Singleton)]
	[InlineData(typeof(GetUsersHandler), ServiceLifetime.Scoped)]
	[InlineData(typeof(IValidator<ChangeRoleCommand>), ServiceLifetime.Singleton)]
	[InlineData(typeof(ChangeRoleHandler), ServiceLifetime.Scoped)]
	[InlineData(typeof(AdminAccess), ServiceLifetime.Singleton)]
	public void AddUsersFeature_EmptyServices_RegistersThePagesServiceWithItsLifetime(Type service, ServiceLifetime lifetime)
	{
		// Arrange
		ServiceCollection services = new();
		IConfiguration configuration = new ConfigurationBuilder().Build();

		// Act
		services.AddUsersFeature(configuration);

		// Assert
		services.Should().ContainSingle(descriptor => descriptor.ServiceType == service)
			.Which.Lifetime.Should().Be(lifetime);
	}

	[Fact]
	public void AddUsersPage_EmptyServices_LeavesTheManagementApiToTheCaller()
	{
		// Arrange
		ServiceCollection services = new();

		// Act
		services.AddUsersPage();

		// Assert
		services.Should().NotContain(descriptor => descriptor.ServiceType == typeof(IManagementApi));
	}

	[Fact]
	public void AddUsersPage_TimeProviderAlreadyRegistered_KeepsIt()
	{
		// Arrange
		ServiceCollection services = new();
		TimeProvider clock = new FixedClock();
		services.AddSingleton(clock);

		// Act
		services.AddUsersPage();

		// Assert
		services.Should().ContainSingle(descriptor => descriptor.ServiceType == typeof(TimeProvider))
			.Which.ImplementationInstance.Should().BeSameAs(clock);
	}

	[Fact]
	public void AddUsersPage_WithAManagementApi_ResolvesTheUsersPagesHandlers()
	{
		// Arrange
		ServiceCollection services = new();
		services.AddLogging();
		services.AddSingleton<IManagementApi>(new InMemoryTenant());
		services.AddUsersPage();
		using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions
		{
			ValidateOnBuild = true,
			ValidateScopes = true,
		});
		using IServiceScope scope = provider.CreateScope();

		// Act
		object[] resolved =
		[
			scope.ServiceProvider.GetRequiredService<GetUsersHandler>(),
			scope.ServiceProvider.GetRequiredService<ChangeRoleHandler>(),
			scope.ServiceProvider.GetRequiredService<AdminAccess>(),
			scope.ServiceProvider.GetRequiredService<IOptions<AdminRevalidationOptions>>().Value,
		];

		// Assert
		resolved.Should().AllSatisfy(service => service.Should().NotBeNull());
	}

	private sealed class FixedClock : TimeProvider;
}
