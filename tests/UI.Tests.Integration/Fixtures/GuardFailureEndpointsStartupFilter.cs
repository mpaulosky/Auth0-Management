// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     GuardFailureEndpointsStartupFilter.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Constraints;
using Microsoft.AspNetCore.Routing.Patterns;

namespace UI.Tests.Integration.Fixtures;

/// <summary>
///   Maps test-only endpoints that the header sign-in guard must refuse rather than skip: an anonymous POST endpoint
///   its reach check doesn't name, route parameters with constraints it can't fill (one given as a string with
///   arguments, one given as a string it doesn't name, and one given as a policy object with no string form), and a
///   catch-all route parameter.
/// </summary>
/// <remarks>
///   They're apart from <see cref="TestOnlyEndpointsStartupFilter" /> because enumerating an app that maps them fails.
///   The constraint endpoints (minlength, bool and policy object) and the catch-all endpoint are only enumerated; only
///   the unnamed POST endpoint receives a request. That POST is why they're mapped in a branch ahead of the app's own
///   pipeline: in Development the app's routing matches a POST to any unknown path against MapStaticAssets'
///   <c>{**path:file}</c> GET fallback and answers 405 itself, so a POST endpoint mapped after it is never reached.
///   Only paths under <c>/test-only</c> take the branch. <c>UseEndpoints</c> still adds their data source to the app's
///   <c>CompositeEndpointDataSource</c>, which is where the enumerated endpoints are found.
/// </remarks>
public sealed class GuardFailureEndpointsStartupFilter : IStartupFilter
{
	/// <summary>
	///   The path of the anonymous POST endpoint with no antiforgery, which answers 200.
	/// </summary>
	public const string UnnamedPostPath = "/test-only/unnamed-post";

	/// <summary>
	///   The route pattern of the endpoint whose route parameter has a string constraint with arguments.
	/// </summary>
	public const string MinLengthPattern = "/test-only/minlength/{id:minlength(3)}";

	/// <summary>
	///   The route pattern of the endpoint whose route parameter has a string constraint the guard doesn't name.
	/// </summary>
	public const string BoolPattern = "/test-only/bool/{id:bool}";

	/// <summary>
	///   The route pattern of the endpoint whose route parameter's constraint is an <c>IntRouteConstraint</c>
	///   object, which leaves its policy reference with no <c>Content</c>.
	/// </summary>
	public const string PolicyObjectPattern = "/test-only/policy-object/{id}";

	/// <summary>
	///   The route pattern of the endpoint with a catch-all route parameter.
	/// </summary>
	public const string CatchAllPattern = "/test-only/catch-all/{**rest}";

	/// <inheritdoc />
	public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
	{
		return app =>
		{
			app.MapWhen(context => context.Request.Path.StartsWithSegments("/test-only", StringComparison.Ordinal),
				branch => branch.UseRouting().UseEndpoints(MapEndpoints));

			next(app);
		};
	}

	private static void MapEndpoints(IEndpointRouteBuilder endpoints)
	{
		endpoints.MapPost(UnnamedPostPath, () => Results.Ok()).AllowAnonymous().DisableAntiforgery();
		endpoints.MapGet(MinLengthPattern, (string id) => Results.Text(id));
		endpoints.MapGet(BoolPattern, (string id) => Results.Text(id));
		endpoints.Map(
			RoutePatternFactory.Parse(PolicyObjectPattern, null, new { id = new IntRouteConstraint() }),
			context => context.Response.WriteAsync("policy-object"));
		endpoints.MapGet(CatchAllPattern, (string rest) => Results.Text(rest));
	}
}
