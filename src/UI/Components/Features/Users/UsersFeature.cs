// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersFeature.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using Auth0.AspNetCore.Authentication;

using FluentValidation;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace UI.Components.Features.Users;

/// <summary>
///   Registers the Users feature: the Machine to Machine application's settings, the Management API boundary, the
///   handlers behind the Users page, which lists the Users, assigns and removes their Roles and creates a Role, the
///   handlers behind the Edit Profile Fields page, which reads and changes one User's Profile Fields, and the Admin
///   revalidation. <see cref="AdminAccess" /> documents when an Admin's access ends, and
///   <see cref="AdminSessionValidator" /> how their cookie session ends.
/// </summary>
public static class UsersFeature
{
	/// <summary>
	///   Adds the Users feature: the Users page's services (<see cref="AddUsersPage" />), the Machine to Machine
	///   application's options, its HTTP client and the <see cref="IManagementApi" /> singleton that calls the
	///   Management API, and the Admin revalidation: its options, bound and validated at start-up,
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

		services.AddUsersPage();

		services.AddOptions<AdminRevalidationOptions>()
			.BindConfiguration(AdminRevalidationOptions.SectionName)
			.ValidateDataAnnotations()
			.ValidateOnStart();

		// AddScoped, not TryAdd: AddRazorComponents, called first, already registered its own provider, and the last
		// registration wins.
		services.AddScoped<AuthenticationStateProvider, AdminRevalidatingAuthenticationStateProvider>();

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

	/// <summary>
	///   Adds what the Users page and the Edit Profile Fields page run on, whichever <see cref="IManagementApi" /> the
	///   caller registers. For the Edit Profile Fields page: the scoped <see cref="GetProfileFieldsHandler" /> and
	///   <see cref="UpdateProfileFieldsHandler" />, the singleton validator of
	///   <see cref="UpdateProfileFieldsCommand" /> and the transient <see cref="EditProfileFieldsModel" /> each visit
	///   to it renders. For the Users page: the
	///   <see cref="UsersAndRolesCache" /> singleton, which keeps the list for every Admin and circuit and which the Admin
	///   checks never read, the scoped <see cref="GetUsersHandler" />, <see cref="ChangeRoleHandler" /> and
	///   <see cref="CreateRoleHandler" />, the singleton validators of <see cref="ChangeRoleCommand" /> and
	///   <see cref="CreateRoleCommand" />, the transient <see cref="UsersListModel" /> each visit to the page
	///   renders, the singleton <see cref="AdminAccess" />, which decides for the
	///   Role change, Role creation and Profile Fields handlers and the Admin revalidation alike whether an Admin keeps
	///   their access
	///   and remembers each removal it finds, the <see cref="AdminRevalidationOptions" /> it reads, and
	///   <see cref="TimeProvider.System" /> unless a <see cref="TimeProvider" /> is already registered.
	///   <see cref="AddUsersFeature" /> adds it, and so do the page's tests, with their own
	///   <see cref="IManagementApi" />, so they run on the app's lifetimes.
	/// </summary>
	/// <param name="services">The service collection to add to.</param>
	/// <returns>The same service collection, for chaining.</returns>
	public static IServiceCollection AddUsersPage(this IServiceCollection services)
	{
		services.TryAddSingleton(TimeProvider.System);

		// A singleton, so every circuit and every Admin shares the one list it keeps.
		services.AddSingleton<UsersAndRolesCache>();
		services.AddScoped<GetUsersHandler>();
		services.AddSingleton<IValidator<ChangeRoleCommand>, ChangeRoleCommandValidator>();
		services.AddScoped<ChangeRoleHandler>();
		services.AddSingleton<IValidator<CreateRoleCommand>, CreateRoleCommandValidator>();
		services.AddScoped<CreateRoleHandler>();
		services.AddScoped<GetProfileFieldsHandler>();
		services.AddSingleton<IValidator<UpdateProfileFieldsCommand>, UpdateProfileFieldsCommandValidator>();
		services.AddScoped<UpdateProfileFieldsHandler>();

		// Transient, so each visit to the page gets its own state: a change still running from an earlier visit in the
		// same circuit can't write into the next one.
		services.AddTransient<UsersListModel>();
		services.AddTransient<EditProfileFieldsModel>();

		// A singleton, so the removals it finds in one circuit, request or Role change end the cookie sessions of every
		// other.
		services.AddSingleton<AdminAccess>();
		services.AddOptions<AdminRevalidationOptions>();

		return services;
	}
}
