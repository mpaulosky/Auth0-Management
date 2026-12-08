// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersFeature.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;

using UI.Security;

namespace UI.Components.Features.Users;

/// <summary>
///   Registers the Users feature: the Machine to Machine application's settings, the Management API boundary, the
///   handler behind the Users page and the Admin revalidation. An Admin's access ends when the Admin Role is removed
///   from them in the Tenant, when they're deleted from the Tenant, or when revalidation fails with
///   <c>ManagementApi.Forbidden</c>: an open circuit switches to unauthenticated, which the open Users page reacts to
///   by hiding its Users, and the cookie session ends on the request that runs the due check, within
///   <c>AdminRevalidation:Interval</c>, or at once when a removal has already been found. The sign-out request skips
///   the check, so it can still end the Admin's sessions.
/// </summary>
public static class UsersFeature
{
	/// <summary>
	///   Adds the Users feature's options, its HTTP client, the <see cref="IManagementApi" /> singleton and the scoped
	///   <see cref="GetUsersHandler" />, and the Admin revalidation: its options, the scoped
	///   <see cref="AdminRevalidationHandler" />, <see cref="AdminRevalidatingAuthenticationStateProvider" /> as the
	///   <see cref="AuthenticationStateProvider" /> for open circuits, the <see cref="AdminRemovals" /> singleton and the
	///   scoped <see cref="AdminSessionValidator" />, run from the cookie scheme's events for each request but the
	///   sign-out request, which skips the check. Access ends when the Admin Role is removed from the Admin in the
	///   Tenant, when the Admin is deleted from the Tenant, or when revalidation fails with
	///   <c>ManagementApi.Forbidden</c>: in an open circuit at its next check, and for a cookie session on the request
	///   that runs the due check, within <c>AdminRevalidation:Interval</c>, or at once when a removal has already been
	///   found, which ends the cookie session.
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

		return services;
	}
}
