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

using UI.Security;

namespace UI.Components.Features.Users;

/// <summary>
///   Registers the Users feature: the Machine to Machine application's settings, the Management API boundary, the
///   handlers behind the Users page, which lists the Users and assigns and removes their Roles, and the Admin
///   revalidation. An Admin's access ends when the Admin Role is removed from them in the Tenant, when they're deleted
///   from the Tenant, or when revalidation fails with <c>ManagementApi.Forbidden</c>: an open circuit switches to
///   unauthenticated, which the open Users page reacts to by hiding its Users, and the cookie session ends on the
///   request that runs the due check, within <c>AdminRevalidation:Interval</c>, or at once when a removal has already
///   been found. It also ends when the caller check of a Role change (assigning or removing a Role) fails its lookup of
///   the Admin's Roles with <c>ManagementApi.Forbidden</c>. <see cref="AdminAccess" /> makes both checks and records
///   each removal it finds in <see cref="AdminRemovals" />, so the cookie session ends on its next request, while an
///   open circuit still ends at its next revalidation check. A cookie session counts as signed in when Auth0 issued its ID token, so a sign-in issued before a found removal is
///   refused at once, as far as Auth0's clock agrees with the server's. The sign-out request skips the check, so it can
///   still end the Admin's sessions.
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
	///   run from the cookie scheme's events for each request but the sign-out request, which skips the check, and from
	///   the Auth0 OpenID Connect scheme's <c>OnTokenValidated</c> event, which records when Auth0 issued the ID token,
	///   for the cookie scheme's sign-in event to record as the session's sign-in time. The <c>OnTokenValidated</c> step
	///   runs after the Auth0 SDK's own handler, and a token the SDK rejects records no issue time. Access ends when the
	///   Admin Role is removed from the Admin in the Tenant, when the Admin is deleted from the Tenant, or when
	///   revalidation fails with <c>ManagementApi.Forbidden</c>: in an open circuit at its next check, and for a cookie
	///   session on the request that runs the due check, within <c>AdminRevalidation:Interval</c>, or at once when a
	///   removal has already been found, which ends the cookie session. Access also ends when the caller check of a Role
	///   change (assigning or removing a Role) fails its lookup of the Admin's Roles with <c>ManagementApi.Forbidden</c>,
	///   which records the removal in <see cref="AdminRemovals" />, so the cookie session ends on its next request.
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

		// The Authentication feature, added first, sets its own cookie events, so these wrap whatever is already there
		// rather than replace it.
		services.Configure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme, options =>
		{
			Func<CookieValidatePrincipalContext, Task> validatePrincipal = options.Events.OnValidatePrincipal;
			options.Events.OnValidatePrincipal = async context =>
			{
				await validatePrincipal(context).ConfigureAwait(false);
				if (context.Principal is null)
				{
					return;
				}

				// Signing out needs no Admin Role, and rejecting the principal here would leave the sign-out endpoint
				// an anonymous caller whose antiforgery token fails, so the Auth0 session would never end. Routing
				// runs before authentication, so the request's endpoint is already known.
				if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<SignOutEndpointMetadata>() is not null)
				{
					return;
				}

				AdminSessionValidator validator =
					context.HttpContext.RequestServices.GetRequiredService<AdminSessionValidator>();
				await validator.ValidatePrincipalAsync(context).ConfigureAwait(false);
			};

			Func<CookieSigningInContext, Task> signingIn = options.Events.OnSigningIn;
			options.Events.OnSigningIn = async context =>
			{
				await signingIn(context).ConfigureAwait(false);
				AdminSessionValidator validator =
					context.HttpContext.RequestServices.GetRequiredService<AdminSessionValidator>();
				await validator.SigningInAsync(context).ConfigureAwait(false);
			};
		});

		// The Auth0 SDK sets its OpenID Connect events in its own Configure, registered by the Authentication feature
		// before this one, so this wraps the SDK's handler, which validates the ID token first. A token the SDK rejects
		// fails the context and records no issue time.
		services.Configure<OpenIdConnectOptions>(Auth0Constants.AuthenticationScheme, options =>
		{
			Func<TokenValidatedContext, Task> tokenValidated = options.Events.OnTokenValidated;
			options.Events.OnTokenValidated = async context =>
			{
				await tokenValidated(context).ConfigureAwait(false);
				if (context.Result?.Failure is not null)
				{
					return;
				}

				AdminSessionValidator validator =
					context.HttpContext.RequestServices.GetRequiredService<AdminSessionValidator>();
				await validator.TokenValidatedAsync(context).ConfigureAwait(false);
			};
		});

		return services;
	}
}
