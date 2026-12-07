// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersFeature.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

using Microsoft.AspNetCore.Components.Authorization;

namespace UI.Components.Features.Users;

/// <summary>
///   Registers the Users feature: the Machine to Machine application's settings, the Management API boundary, the
///   handler behind the Users page and the revalidation that switches an open circuit to unauthenticated once the
///   Admin Role is removed in the Tenant, which the open Users page reacts to by hiding its Users.
/// </summary>
public static class UsersFeature
{
	/// <summary>
	///   Adds the Users feature's options, its HTTP client, the <see cref="IManagementApi" /> singleton and the scoped
	///   <see cref="GetUsersHandler" />, and the Admin revalidation: its options, the scoped
	///   <see cref="AdminRevalidationHandler" /> and <see cref="AdminRevalidatingAuthenticationStateProvider" /> as the
	///   <see cref="AuthenticationStateProvider" />.
	/// </summary>
	/// <param name="services">The service collection to add to.</param>
	/// <param name="configuration">The app's configuration.</param>
	/// <returns>The same service collection, for chaining.</returns>
	public static IServiceCollection AddUsersFeature(this IServiceCollection services, IConfiguration configuration)
	{
		ArgumentNullException.ThrowIfNull(configuration);

		services.AddOptions<ManagementApiOptions>()
			.BindConfiguration(ManagementApiOptions.SectionName)
			.ValidateDataAnnotations()
			.ValidateOnStart();

		services.AddHttpClient(Auth0ManagementApi.HttpClientName);

		// A singleton, so the client-credentials token it caches is reused across requests until it nears expiry.
		services.AddSingleton<IManagementApi, Auth0ManagementApi>();

		services.AddScoped<GetUsersHandler>();

		services.AddOptions<AdminRevalidationOptions>()
			.BindConfiguration(AdminRevalidationOptions.SectionName)
			.ValidateDataAnnotations()
			.ValidateOnStart();

		services.AddScoped<AdminRevalidationHandler>();

		// AddScoped, not TryAdd: AddRazorComponents, called first, already registered its own provider, and the last
		// registration wins.
		services.AddScoped<AuthenticationStateProvider, AdminRevalidatingAuthenticationStateProvider>();

		return services;
	}
}
