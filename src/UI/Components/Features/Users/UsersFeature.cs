// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersFeature.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

using Auth0.AspNetCore.Authentication;

using FluentValidation;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Components.Authorization;

namespace UI.Components.Features.Users;

/// <summary>
///   Registers the Users feature: the Machine to Machine application's settings, the Management API boundary, the
///   handlers behind the Users page, which lists the Users and assigns and removes their Roles, and the Admin
///   revalidation. <see cref="AdminAccess" /> documents when an Admin's access ends, and
///   <see cref="AdminSessionValidator" /> how their cookie session ends.
/// </summary>
public static class UsersFeature
{
	/// <summary>
	///   Adds the Users feature's options, its HTTP client, the <see cref="IManagementApi" /> singleton, the
	///   <see cref="UsersAndRolesCache" /> singleton, which keeps the Users page's list for every Admin and circuit and
	///   which the Admin checks never read, the scoped <see cref="GetUsersHandler" />, <see cref="AssignRoleHandler" />
	///   and <see cref="RemoveRoleHandler" />, the singleton validators of <see cref="AssignRoleCommand" /> and
	///   <see cref="RemoveRoleCommand" />, the scoped <see cref="AdminAccess" />, which decides for the Role change
	///   handlers and the Admin revalidation alike whether an Admin keeps their access and records each removal it finds
	///   in the <see cref="AdminRemovals" /> singleton, and the Admin revalidation: its options,
	///   <see cref="AdminRevalidatingAuthenticationStateProvider" /> as the <see cref="AuthenticationStateProvider" />
	///   for open circuits, and the scoped <see cref="AdminSessionValidator" />,
	///   which <see cref="AdminSessionEvents" /> runs from the cookie and Auth0 OpenID Connect schemes' events.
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

		// A singleton, so every circuit and every Admin shares the one list it keeps.
		services.AddSingleton<UsersAndRolesCache>();
		services.AddScoped<GetUsersHandler>();
		services.AddSingleton<IValidator<AssignRoleCommand>, AssignRoleCommandValidator>();
		services.AddSingleton<IValidator<RemoveRoleCommand>, RemoveRoleCommandValidator>();
		services.AddScoped<AssignRoleHandler>();
		services.AddScoped<RemoveRoleHandler>();

		// Scoped, like the Role change handlers and the revalidation checks that ask it.
		services.AddScoped<AdminAccess>();

		services.AddOptions<AdminRevalidationOptions>()
			.BindConfiguration(AdminRevalidationOptions.SectionName)
			.ValidateDataAnnotations()
			.ValidateOnStart();

		// AddScoped, not TryAdd: AddRazorComponents, called first, already registered its own provider, and the last
		// registration wins.
		services.AddScoped<AuthenticationStateProvider, AdminRevalidatingAuthenticationStateProvider>();

		services.AddSingleton<AdminRemovals>();
		services.AddScoped<AdminSessionValidator>();

		// These must stay here, registered after the Authentication feature's, which Program.cs adds first: the
		// Authentication feature and the Auth0 SDK set their own events in their Configure calls, so these wrap their
		// handlers rather than replace them, and the SDK's handler validates the ID token before its issue time is
		// recorded.
		services.Configure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme,
			options => AdminSessionEvents.WrapCookieEvents(options.Events));
		services.Configure<OpenIdConnectOptions>(Auth0Constants.AuthenticationScheme,
			options => AdminSessionEvents.WrapOpenIdConnectEvents(options.Events));

		return services;
	}
}
