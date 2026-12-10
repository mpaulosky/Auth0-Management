// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ThemeEndpoints.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using Domain.Constants;

using UI.DisplayPreferences;

namespace UI.Components.Features.Themes;

/// <summary>
///   The Theme as a Display Preference: its path, shared by its registration and its control, and its endpoint.
/// </summary>
public static class ThemeEndpoints
{
	/// <summary>
	///   The antiforgery-protected path that sets or deletes the <c>theme</c> cookie.
	/// </summary>
	public const string Path = "/theme";

	/// <summary>
	///   The Theme's path, its <c>theme</c> form field and its <c>theme</c> cookie.
	/// </summary>
	public static readonly DisplayPreference Preference = new(Path, "theme", ApplicationConstants.ThemeCookie);

	/// <summary>
	///   Maps the antiforgery-protected POST endpoint that sets or deletes the <c>theme</c> cookie, and the GET/HEAD
	///   endpoint that answers 405 for it.
	/// </summary>
	/// <param name="endpoints">The endpoint route builder to map onto.</param>
	/// <returns>The same endpoint route builder, for chaining.</returns>
	public static IEndpointRouteBuilder MapThemeEndpoints(this IEndpointRouteBuilder endpoints)
	{
		// The cookie holds the same lowercase name as data-theme. System has no name, so choosing it deletes the cookie.
		return endpoints.MapDisplayPreference<SetThemeHandler, Theme>(Preference,
			static (handler, value) => handler.Handle(new SetThemeCommand(value)), static theme => theme.ToDataTheme());
	}
}
