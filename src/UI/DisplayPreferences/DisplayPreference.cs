// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     DisplayPreference.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

namespace UI.DisplayPreferences;

/// <summary>
///   A Display Preference, a Theme or a Palette: where it's posted, the form field it's posted in, and the cookie it's
///   kept in, which the server reads while prerendering so the first paint is already right.
/// </summary>
/// <param name="Path">The path its POST endpoint answers on, such as <c>/theme</c>.</param>
/// <param name="FormField">The form field the picked value is posted in.</param>
/// <param name="CookieName">The cookie the value is kept in.</param>
public sealed record DisplayPreference(string Path, string FormField, string CookieName)
{
	/// <summary>
	///   Reads the kept value from the request's cookie.
	/// </summary>
	/// <param name="context">The request, or <see langword="null" /> when rendering without one.</param>
	/// <returns>The cookie's raw value, or <see langword="null" /> when there's no request or no cookie.</returns>
	public string? Read(HttpContext? context)
	{
		return context?.Request.Cookies[CookieName];
	}
}
