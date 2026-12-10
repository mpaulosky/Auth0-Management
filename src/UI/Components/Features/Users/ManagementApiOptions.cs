// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ManagementApiOptions.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using System.ComponentModel.DataAnnotations;

namespace UI.Components.Features.Users;

/// <summary>
///   The Machine to Machine application's settings, bound from the <c>Auth0:Management</c> section and validated on
///   startup. They're separate from the sign-in application's <c>Auth0</c> settings and never fall back to them.
/// </summary>
public sealed class ManagementApiOptions
{
	/// <summary>
	///   The configuration section these options bind from.
	/// </summary>
	public const string SectionName = "Auth0:Management";

	/// <summary>
	///   The Tenant's domain for the Management API, as a host only (for example <c>my-tenant.us.auth0.com</c>).
	/// </summary>
	[Required(ErrorMessage =
		"Auth0:Management:Domain is required. Set it in user secrets or the Auth0__Management__Domain environment variable.")]
	[RegularExpression(@"^[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)+$",
		ErrorMessage =
			"Auth0:Management:Domain must be the tenant's host only, such as my-tenant.us.auth0.com, with no scheme, port or path.")]
	public string Domain { get; set; } = string.Empty;

	/// <summary>
	///   The Machine to Machine application's client ID.
	/// </summary>
	[Required(ErrorMessage =
		"Auth0:Management:ClientId is required. Set it in user secrets or the Auth0__Management__ClientId environment variable.")]
	public string ClientId { get; set; } = string.Empty;

	/// <summary>
	///   The Machine to Machine application's client secret.
	/// </summary>
	[Required(ErrorMessage =
		"Auth0:Management:ClientSecret is required. Set it in user secrets or the Auth0__Management__ClientSecret environment variable.")]
	public string ClientSecret { get; set; } = string.Empty;

	/// <summary>
	///   The audience the token is requested for. When it's unset, the audience is
	///   <c>https://{Domain}/api/v2/</c>.
	/// </summary>
	public string? Audience { get; set; }
}
