// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UiWebApplicationFactory.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

using UI.InMemory;

namespace UI.Tests.Integration.Fixtures;

/// <summary>
///   A <see cref="WebApplicationFactory{TEntryPoint}" /> for <c>Program</c> with <see cref="InMemoryHost" />'s
///   placeholder Auth0 settings and <see cref="TestAuthHandler" />, so the app's authentication pipeline can be
///   exercised without a real Auth0 tenant.
/// </summary>
public class UiWebApplicationFactory : WebApplicationFactory<Program>
{
	/// <summary>
	///   Whether the app gets <see cref="TestAuthHandler" /> as its default authenticate scheme. A derived fixture
	///   returns <see langword="false" /> to run the app with only its own authentication registrations.
	/// </summary>
	protected virtual bool UsesTestAuthHandler => true;

	/// <inheritdoc />
	protected override void ConfigureWebHost(IWebHostBuilder builder)
	{
		ArgumentNullException.ThrowIfNull(builder);

		builder.UseInMemoryAuth0Settings();

		builder.ConfigureTestServices(services =>
		{
			if (UsesTestAuthHandler)
			{
				services.AddInMemorySignIn<TestAuthHandler>(TestAuthHandler.SchemeName);
			}

			// Configure (not PostConfigure) runs before OpenIdConnect's own post-configure turns Configuration
			// into a static configuration manager, so the handler never fetches the discovery document.
			services.Configure<OpenIdConnectOptions>("Auth0", options =>
				options.Configuration = new OpenIdConnectConfiguration
				{
					AuthorizationEndpoint = $"https://{InMemoryHost.Domain}/authorize",
					EndSessionEndpoint = $"https://{InMemoryHost.Domain}/v2/logout",
					Issuer = $"https://{InMemoryHost.Domain}/",
				});
		});
	}
}
