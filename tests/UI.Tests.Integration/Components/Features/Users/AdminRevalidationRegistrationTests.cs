// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminRevalidationRegistrationTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

using UI.Components.Features.Users;
using UI.Tests.Integration.Fixtures;

namespace UI.Tests.Integration.Components.Features.Users;

public class AdminRevalidationRegistrationTests : IClassFixture<UiWebApplicationFactory>
{
	private readonly UiWebApplicationFactory _factory;

	public AdminRevalidationRegistrationTests(UiWebApplicationFactory factory)
	{
		ArgumentNullException.ThrowIfNull(factory);

		_factory = factory;
	}

	[Fact]
	public async Task AuthenticationStateProvider_AppServices_IsAdminRevalidatingProvider()
	{
		// Arrange
		await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();

		// Act
		AuthenticationStateProvider provider = scope.ServiceProvider.GetRequiredService<AuthenticationStateProvider>();

		// Assert
		provider.Should().BeOfType<AdminRevalidatingAuthenticationStateProvider>();
	}
}
