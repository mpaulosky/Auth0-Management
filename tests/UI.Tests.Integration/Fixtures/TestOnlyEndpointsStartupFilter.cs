// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     TestOnlyEndpointsStartupFilter.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Integration
// =============================================

using Domain.Constants;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace UI.Tests.Integration.Fixtures;

/// <summary>
///   Maps two test-only endpoints that require authorization in ways the app doesn't use yet: one with a route
///   parameter, and one secured with an <see cref="AuthorizationPolicy" /> object instead of <see cref="IAuthorizeData" />.
///   The app maps neither, so tests that enumerate its endpoints use them to prove the enumeration covers both.
/// </summary>
/// <remarks>
///   The endpoints are mapped after the app's own pipeline, so only a path none of the app's endpoints matches reaches
///   them. <c>UseEndpoints</c> also adds their data source to the app's <c>CompositeEndpointDataSource</c>, where tests
///   find them alongside the app's own.
/// </remarks>
public sealed class TestOnlyEndpointsStartupFilter : IStartupFilter
{
	/// <summary>
	///   The route pattern of the endpoint with a route parameter, secured with <c>RequireAuthorization()</c>.
	/// </summary>
	public const string GuardedPattern = "/test-only/guarded/{id}";

	/// <summary>
	///   The path of the endpoint secured only by an <see cref="AuthorizationPolicy" /> in its metadata, with no
	///   <see cref="IAuthorizeData" />.
	/// </summary>
	public const string PolicyPath = "/test-only/policy";

	/// <inheritdoc />
	public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
	{
		return app =>
		{
			next(app);

			app.UseRouting();
			app.UseAuthorization();
			app.UseEndpoints(endpoints =>
			{
				endpoints.MapGet(GuardedPattern, (string id) => Results.Text(id)).RequireAuthorization();
				// RequireAuthorization(AuthorizationPolicy) adds an AuthorizeAttribute next to the policy, so it would carry
				// IAuthorizeData too. The policy goes in as bare metadata instead, which the authorization middleware
				// enforces just the same.
				endpoints.MapGet(PolicyPath, () => Results.Text("policy"))
					.WithMetadata(new AuthorizationPolicyBuilder()
						.RequireRole(ApplicationConstants.AdminRole)
						.Build());
			});
		};
	}
}
