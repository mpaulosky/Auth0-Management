// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ManagementApiErrors.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using Domain.Abstractions;

namespace UI.Components.Features.Users;

/// <summary>
///   The stable codes, and their readable messages, of the Management API's failures. The messages are fixed: Auth0's
///   own error text goes only to the log. Every <c>IManagementApi</c> adapter builds its errors with <see cref="For" />,
///   so the adapters can't pair a code with a different message.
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

	/// <summary>The Tenant already holds a Role with the name a new Role was to get.</summary>
	public const string RoleAlreadyExists = "Role.AlreadyExists";

	/// <summary>
	///   Auth0 won't change the User's profile, such as for a social or enterprise User whose connection updates it at
	///   each sign-in.
	/// </summary>
	public const string FieldNotEditable = "User.FieldNotEditable";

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

	/// <summary>The message for <see cref="RoleAlreadyExists" />.</summary>
	public const string RoleAlreadyExistsMessage = "A Role with that name already exists.";

	/// <summary>The message for <see cref="FieldNotEditable" />.</summary>
	public const string FieldNotEditableMessage =
		"Auth0 won't change this User's profile, because their social or enterprise connection updates it at each " +
		"sign-in.";

	/// <summary>
	///   Builds the error a Management API call fails with: <paramref name="code" /> with its fixed message.
	/// </summary>
	/// <param name="code">One of this class's codes.</param>
	/// <returns>The code with its fixed message.</returns>
	/// <exception cref="ArgumentOutOfRangeException">
	///   <paramref name="code" /> isn't one of this class's codes, which is a bug in the caller.
	/// </exception>
	public static ResultError For(string code)
	{
		return code switch
		{
			RoleNotFound => new ResultError(code, RoleNotFoundMessage),
			UserNotFound => new ResultError(code, UserNotFoundMessage),
			RateLimited => new ResultError(code, RateLimitedMessage),
			Forbidden => new ResultError(code, ForbiddenMessage),
			Unavailable => new ResultError(code, UnavailableMessage),
			RoleAlreadyExists => new ResultError(code, RoleAlreadyExistsMessage),
			FieldNotEditable => new ResultError(code, FieldNotEditableMessage),
			_ => throw new ArgumentOutOfRangeException(nameof(code), code, "A code without a ManagementApiErrors message."),
		};
	}
}
