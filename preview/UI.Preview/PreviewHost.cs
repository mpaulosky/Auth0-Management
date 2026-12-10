// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     PreviewHost.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Preview
// =============================================

using System.Net;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using UI.Components.Features.Users;
using UI.InMemory;

namespace UI.Preview;

// The app's own Program on a real loopback port, with Auth0 and the Management API stood in for.
internal sealed class PreviewHost : WebApplicationFactory<Program>
{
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

		builder.UseInMemoryAuth0Settings();

		builder.ConfigureTestServices(services =>
		{
			services.AddInMemorySignIn<PreviewAuthenticationHandler>(PreviewAuthenticationHandler.SchemeName);
			services.RemoveAll<IManagementApi>();
			services.AddSingleton<IManagementApi, PreviewManagementApi>();
			services.AddSingleton<IStartupFilter, PreviewSignInStartupFilter>();
		});
	}
}
