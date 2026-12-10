// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     PaletteEndpoints.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using Domain.Constants;

using UI.DisplayPreferences;

namespace UI.Components.Features.Palettes;

/// <summary>
///   The Palette as a Display Preference: its path, shared by its registration and its menu, and its endpoint.
/// </summary>
public static class PaletteEndpoints
{
	/// <summary>
	///   The path that sets the visitor's Palette.
	/// </summary>
	public const string Path = "/palette";

	/// <summary>
	///   The Palette's path, its <c>palette</c> form field and its <c>palette</c> cookie.
	/// </summary>
	public static readonly DisplayPreference Preference = new(Path, "palette", ApplicationConstants.PaletteCookie);

	/// <summary>
	///   Maps the antiforgery-protected POST endpoint that sets the <c>palette</c> cookie, and the GET/HEAD endpoint
	///   that answers 405 for it.
	/// </summary>
	/// <param name="endpoints">The endpoint route builder to map onto.</param>
	/// <returns>The same endpoint route builder, for chaining.</returns>
	public static IEndpointRouteBuilder MapPaletteEndpoints(this IEndpointRouteBuilder endpoints)
	{
		// Every Palette has a cookie value, so the cookie is never deleted: there's no "follow the OS" Palette.
		return endpoints.MapDisplayPreference<SetPaletteHandler, Palette>(Preference,
			static (handler, value) => handler.Handle(new SetPaletteCommand(value)), static palette => palette.ToCookieValue());
	}
}
