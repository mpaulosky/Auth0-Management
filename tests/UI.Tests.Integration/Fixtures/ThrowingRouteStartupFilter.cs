// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ThrowingRouteStartupFilter.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace UI.Tests.Integration.Fixtures;

/// <summary>
///   Adds a test-only path that throws, so the app's exception handling can be exercised. The app itself has no
///   route that throws on purpose.
/// </summary>
/// <remarks>
///   The terminal middleware is added after the app's own pipeline, so it sits inside <c>UseExceptionHandler</c> and
///   only a path no endpoint matches reaches it. Added before <c>next(app)</c>, it would sit outside the handler.
/// </remarks>
public sealed class ThrowingRouteStartupFilter : IStartupFilter
{
	/// <summary>
	///   The path whose request throws.
	/// </summary>
	public const string Path = "/test-only/throw";

	/// <inheritdoc />
	public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
	{
		return app =>
		{
			next(app);

			app.Use((context, nextMiddleware) =>
			{
				if (context.Request.Path.Equals(Path, StringComparison.OrdinalIgnoreCase))
				{
					throw new InvalidOperationException("Thrown by the test-only route.");
				}

				return nextMiddleware(context);
			});
		};
	}
}
