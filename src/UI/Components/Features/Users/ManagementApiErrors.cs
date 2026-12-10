// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ManagementApiErrors.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

namespace UI.Components.Features.Users;

/// <summary>
///   The stable codes, and their readable messages, of the Management API's failures. The messages are fixed: Auth0's
///   own error text goes only to the log.
/// </summary>
public static class ManagementApiErrors
{
	/// <summary>The Role doesn't exist in the Tenant.</summary>
	public const string RoleNotFound = "Role.NotFound";

	/// <summary>The User doesn't exist in the Tenant.</summary>
	public const string UserNotFound = "User.NotFound";

	/// <summary>The Management API refused the call for now because of its rate limit.</summary>
	public const string RateLimited = "ManagementApi.RateLimited";

	/// <summary>The Machine to Machine application isn't allowed the call, such as for a missing scope.</summary>
	public const string Forbidden = "ManagementApi.Forbidden";

	/// <summary>The Management API, or the token it needs, couldn't be reached or failed.</summary>
	public const string Unavailable = "ManagementApi.Unavailable";

	/// <summary>The message for <see cref="RoleNotFound" />.</summary>
	public const string RoleNotFoundMessage = "The Role wasn't found. It may have been deleted in Auth0.";

	/// <summary>The message for <see cref="UserNotFound" />.</summary>
	public const string UserNotFoundMessage = "The User wasn't found. They may have been deleted in Auth0.";

	/// <summary>The message for <see cref="RateLimited" />.</summary>
	public const string RateLimitedMessage = "Auth0 is receiving too many requests. Wait a moment and try again.";

	/// <summary>The message for <see cref="Forbidden" />.</summary>
	public const string ForbiddenMessage =
		"The app isn't allowed to do that in Auth0. Check the Machine to Machine application's scopes.";

	/// <summary>The message for <see cref="Unavailable" />.</summary>
	public const string UnavailableMessage = "Auth0 couldn't be reached. Try again later.";
}
