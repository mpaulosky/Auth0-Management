// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ApplicationConstants.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  Domain
// =============================================

namespace Domain.Constants;

/// <summary>
///   Names the app relies on in more than one project.
/// </summary>
public static class ApplicationConstants
{
	/// <summary>
	///   The app's display name.
	/// </summary>
	public const string AppName = "Auth0 Management";

	/// <summary>
	///   The AppHost's resource name for the Blazor Web App.
	/// </summary>
	public const string Website = "WebApp";

	/// <summary>
	///   The authorization policy every page and endpoint that reads or changes Users or Roles requires.
	/// </summary>
	public const string AdminPolicy = "AdminOnly";

	/// <summary>
	///   The Auth0 Role that grants the Admin policy. It must match the Role's name in the Tenant exactly.
	/// </summary>
	public const string AdminRole = "Admin";

	/// <summary>
	///   The cookie that keeps a Visitor's or User's Theme.
	/// </summary>
	public const string ThemeCookie = "theme";

	/// <summary>
	///   The cookie that keeps a Visitor's or User's Palette.
	/// </summary>
	public const string PaletteCookie = "palette";
}
