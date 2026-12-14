// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     SignInScopes.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

namespace UI.Components.Features.Authentication;

/// <summary>
///   The scopes sign-in asks Auth0 for. The Profile page shows the User's email, which Auth0 puts in the ID token
///   only when sign-in asks for the <c>email</c> scope.
/// </summary>
public static class SignInScopes
{
	private static readonly string[] Required = ["openid", "profile", "email"];

	/// <summary>
	///   Adds <c>openid</c>, <c>profile</c> and <c>email</c> to a space-separated scope. The scopes already asked for
	///   are kept, in their order, and none is asked for twice.
	/// </summary>
	/// <param name="scope">The scope asked for so far, or <see langword="null" /> for none.</param>
	/// <returns>The space-separated scope to ask for.</returns>
	public static string With(string? scope)
	{
		return string.Join(' ', (scope ?? string.Empty)
			.Split(' ', StringSplitOptions.RemoveEmptyEntries)
			.Union(Required, StringComparer.Ordinal));
	}
}
