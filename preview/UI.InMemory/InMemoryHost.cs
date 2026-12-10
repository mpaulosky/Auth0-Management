// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     InMemoryHost.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.InMemory
// =============================================

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

using UI.Components.Features.Authentication;

namespace UI.InMemory;

/// <summary>
///   What runs the app without a real Tenant, shared by the preview and the integration tests: placeholder settings
///   for both Auth0 applications and a made-up sign-in as the default scheme. <see cref="InMemoryTenant" /> stands in
///   for the Management API.
/// </summary>
public static class InMemoryHost
{
	/// <summary>
	///   The sign-in application's domain. The <c>.invalid</c> TLD never resolves, so nothing can reach a real Tenant by
	///   accident.
	/// </summary>
	public const string Domain = "auth0.placeholder.invalid";

	/// <summary>
	///   The sign-in application's client ID.
	/// </summary>
	public const string ClientId = "placeholder-client-id";

	/// <summary>
	///   The sign-in application's client secret.
	/// </summary>
	public const string ClientSecret = "placeholder-client-secret";

	/// <summary>
	///   The Machine to Machine application's domain. Like <see cref="Domain" /> it never resolves, and it differs from
	///   it so a test can tell the two applications apart.
	/// </summary>
	public const string ManagementDomain = "management.placeholder.invalid";

	/// <summary>
	///   The Machine to Machine application's client ID.
	/// </summary>
	public const string ManagementClientId = "placeholder-management-client-id";

	/// <summary>
	///   The Machine to Machine application's client secret.
	/// </summary>
	public const string ManagementClientSecret = "placeholder-management-client-secret";

	/// <summary>
	///   Every setting the app needs to start, by configuration key.
	/// </summary>
	public static IReadOnlyDictionary<string, string> Settings { get; } = new Dictionary<string, string>
	{
		["Auth0:Domain"] = Domain,
		["Auth0:ClientId"] = ClientId,
		["Auth0:ClientSecret"] = ClientSecret,
		["Auth0:RoleClaimType"] = Auth0Options.DefaultRoleClaimType,
		["Auth0:Management:Domain"] = ManagementDomain,
		["Auth0:Management:ClientId"] = ManagementClientId,
		["Auth0:Management:ClientSecret"] = ManagementClientSecret,
	};

	/// <summary>
	///   Gives the app <see cref="Settings" />.
	/// </summary>
	/// <param name="builder">The app's web host builder.</param>
	/// <returns>The same builder, for chaining.</returns>
	public static IWebHostBuilder UseInMemoryAuth0Settings(this IWebHostBuilder builder)
	{
		ArgumentNullException.ThrowIfNull(builder);

		// UseSetting feeds Program as a command-line argument, so it wins over environment variables and is there while
		// services are registered: Auth0's SDK reads its options at registration, when ConfigureAppConfiguration (applied
		// only at Build()) would be too late.
		foreach ((string key, string value) in Settings)
		{
			builder.UseSetting(key, value);
		}

		return builder;
	}

	/// <summary>
	///   Registers <typeparamref name="THandler" /> under <paramref name="schemeName" /> and makes it the default
	///   authenticate scheme.
	/// </summary>
	/// <typeparam name="THandler">The made-up sign-in, which says where its identity comes from.</typeparam>
	/// <param name="services">The app's services.</param>
	/// <param name="schemeName">The scheme's name.</param>
	/// <returns>The same services, for chaining.</returns>
	public static IServiceCollection AddInMemorySignIn<THandler>(this IServiceCollection services, string schemeName)
		where THandler : InMemorySignInHandler
	{
		ArgumentNullException.ThrowIfNull(services);
		ArgumentException.ThrowIfNullOrEmpty(schemeName);

		services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, THandler>(schemeName, null);

		// A plain AddAuthentication(schemeName) loses to the Auth0 SDK's own scheme-specific defaults, so the default
		// scheme is forced here instead.
		services.Configure<AuthenticationOptions>(options => options.DefaultAuthenticateScheme = schemeName);

		return services;
	}
}
