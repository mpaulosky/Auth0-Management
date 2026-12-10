// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     PreviewSignInStartupFilter.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Preview
// =============================================

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

using UI.Components.Features.Authentication;
using UI.Security;

namespace UI.Preview;

// Answers the app's own sign-in and sign-out paths before the app does. Opening an Admin page sends a Visitor to the
// sign-in path, so a browser lands on the page signed in, with nothing to type.
#pragma warning disable CA1812 // Created by dependency injection.
internal sealed class PreviewSignInStartupFilter : IStartupFilter
#pragma warning restore CA1812
{
	public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
	{
		return app =>
		{
			app.Use((context, proceed) =>
			{
				if (context.Request.Path == AuthenticationEndpoints.LoginPath)
				{
					context.Response.Cookies.Append(PreviewAuthenticationHandler.CookieName, "1",
						new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax });
					context.Response.Redirect(LocalReturnUrl.OrRoot(context.Request.Query["returnUrl"]));
					return Task.CompletedTask;
				}

				if (context.Request.Path == AuthenticationEndpoints.LogoutPath)
				{
					context.Response.Cookies.Delete(PreviewAuthenticationHandler.CookieName);
					context.Response.Redirect("/");
					return Task.CompletedTask;
				}

				return proceed(context);
			});
			next(app);
		};
	}
}
