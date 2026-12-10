// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     DisplayPreferenceEndpoints.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using Domain.Abstractions;

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;

using UI.Security;

namespace UI.DisplayPreferences;

/// <summary>
///   Maps a Display Preference's endpoint: the HTTP and cookie side every preference shares, while its slice's handler
///   decides which values it accepts.
/// </summary>
public static class DisplayPreferenceEndpoints
{
	/// <summary>
	///   Maps the antiforgery-protected POST endpoint that sets or deletes <paramref name="preference" />'s cookie, and
	///   the GET/HEAD endpoint that answers 405 for it.
	/// </summary>
	/// <typeparam name="THandler">The slice's handler, resolved from DI for each request.</typeparam>
	/// <typeparam name="TValue">The slice's value, such as a Theme.</typeparam>
	/// <param name="endpoints">The endpoint route builder to map onto.</param>
	/// <param name="preference">The preference's path, form field and cookie.</param>
	/// <param name="set">
	///   Runs the slice's use case on the posted value, <see langword="null" /> when the field is missing; a failed
	///   <see cref="Result{T}" /> comes back as ProblemDetails with its code.
	/// </param>
	/// <param name="toCookie">The cookie's value for an accepted value, or <see langword="null" /> to delete the cookie.</param>
	/// <returns>The same endpoint route builder, for chaining.</returns>
	public static IEndpointRouteBuilder MapDisplayPreference<THandler, TValue>(this IEndpointRouteBuilder endpoints,
		DisplayPreference preference, Func<THandler, string?, Result<TValue>> set, Func<TValue, string?> toCookie)
		where THandler : notnull
	{
		ArgumentNullException.ThrowIfNull(endpoints);
		ArgumentNullException.ThrowIfNull(preference);
		ArgumentNullException.ThrowIfNull(set);
		ArgumentNullException.ThrowIfNull(toCookie);

		endpoints.MapPost(preference.Path, (HttpContext context, IAntiforgery antiforgery, THandler handler) =>
			SetAsync(context, antiforgery, preference, value => set(handler, value), toCookie));

		// Setting a preference changes state, so it's POST only. Routing would answer a GET with 405 itself, but in
		// Development MapStaticAssets adds a {**path:file} GET fallback that wins the method match and then 404s.
		endpoints.MapMethods(preference.Path, [HttpMethods.Get, HttpMethods.Head], MethodNotAllowed);

		return endpoints;
	}

	private static StatusCodeHttpResult MethodNotAllowed(HttpResponse response)
	{
		response.Headers.Allow = HttpMethods.Post;

		return TypedResults.StatusCode(StatusCodes.Status405MethodNotAllowed);
	}

	// The endpoint binds no form, so minimal APIs don't validate the antiforgery token for it and paint a 400 over the
	// page; it does so itself. A token that fails, most often from a stale tab, returns the caller to the page they
	// were on and changes nothing.
	private static async Task<Results<RedirectHttpResult, ProblemHttpResult>> SetAsync<TValue>(HttpContext context,
		IAntiforgery antiforgery, DisplayPreference preference, Func<string?, Result<TValue>> set,
		Func<TValue, string?> toCookie)
	{
		bool tokenIsValid = await antiforgery.IsRequestValidAsync(context).ConfigureAwait(false);

		// ReadFormAsync throws on a body that isn't a form, and only a crafted post sends one; it then has no valid token
		// either, so an empty form sends it home like any other failed token instead of to the error page.
		IFormCollection form = context.Request.HasFormContentType
			? await context.Request.ReadFormAsync(context.RequestAborted).ConfigureAwait(false)
			: FormCollection.Empty;
		string returnUrl = LocalReturnUrl.OrRoot(form["returnUrl"]);

		if (!tokenIsValid)
		{
			return TypedResults.LocalRedirect(returnUrl);
		}

		Result<TValue> result = set(form[preference.FormField]);

		// Only a crafted post can send a value the slice doesn't know, so it gets ProblemDetails rather than a page.
		if (result.Error is { } error)
		{
			return TypedResults.Problem(detail: error.Message, statusCode: StatusCodes.Status400BadRequest,
				extensions: [new KeyValuePair<string, object?>("code", error.Code)]);
		}

		// The validated result holds a value. A value with no cookie, such as the System Theme, deletes the cookie with
		// the same options it was set with.
		string? cookieValue = toCookie(result.Value!);
		if (cookieValue is null)
		{
			context.Response.Cookies.Delete(preference.CookieName, CreateCookieOptions());
		}
		else
		{
			context.Response.Cookies.Append(preference.CookieName, cookieValue, CreateCookieOptions());
		}

		// A 302, never a 307, so the browser follows it with a GET to a Razor page, which an enhanced post needs.
		return TypedResults.LocalRedirect(returnUrl);
	}

	// A Display Preference needs no consent, so the cookie is essential. Each choice re-issues it, so the year runs from
	// the last choice. Built per call because CookieOptions is mutable.
	private static CookieOptions CreateCookieOptions()
	{
		return new CookieOptions
		{
			MaxAge = TimeSpan.FromDays(365),
			SameSite = SameSiteMode.Lax,
			Secure = true,
			HttpOnly = true,
			Path = "/",
			IsEssential = true,
		};
	}
}
