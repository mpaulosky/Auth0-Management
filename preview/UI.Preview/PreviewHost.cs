// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     PreviewHost.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Preview
// =============================================

using System.Net;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using UI.Components.Features.Authentication;
using UI.Components.Features.Users;

namespace UI.Preview;

// The app's own Program on a real loopback port, with Auth0 and the Management API stood in for.
internal sealed class PreviewHost : WebApplicationFactory<Program>
{
	// The .invalid TLD never resolves, so the preview can't reach a real Tenant by accident.
	private const string Domain = "auth0.preview.invalid";

	public Uri Address => ClientOptions.BaseAddress;

	public static PreviewHost Start(int port)
	{
		PreviewHost host = new();
		host.UseKestrel(options => options.Listen(IPAddress.Loopback, port));
		host.StartServer();
		return host;
	}

	protected override void ConfigureWebHost(IWebHostBuilder builder)
	{
		ArgumentNullException.ThrowIfNull(builder);
		builder.UseEnvironment("Development");

		// UseSetting wins over environment variables, so real settings in the shell are never used.
		builder.UseSetting("Auth0:Domain", Domain);
		builder.UseSetting("Auth0:ClientId", "preview");
		builder.UseSetting("Auth0:ClientSecret", "preview");
		builder.UseSetting("Auth0:RoleClaimType", Auth0Options.DefaultRoleClaimType);
		builder.UseSetting("Auth0:Management:Domain", Domain);
		builder.UseSetting("Auth0:Management:ClientId", "preview");
		builder.UseSetting("Auth0:Management:ClientSecret", "preview");

		builder.ConfigureTestServices(services =>
		{
			services.AddAuthentication()
				.AddScheme<AuthenticationSchemeOptions, PreviewAuthenticationHandler>(PreviewAuthenticationHandler.SchemeName, null);
			services.Configure<AuthenticationOptions>(options =>
				options.DefaultAuthenticateScheme = PreviewAuthenticationHandler.SchemeName);
			services.RemoveAll<IManagementApi>();
			services.AddSingleton<IManagementApi, PreviewManagementApi>();
			services.AddSingleton<IStartupFilter, PreviewSignInStartupFilter>();
		});
	}
}
