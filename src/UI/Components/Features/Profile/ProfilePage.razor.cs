// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ProfilePage.razor.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using System.Security.Claims;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace UI.Components.Features.Profile;

/// <summary>
///   The Profile page: a summary of the signed-in User (name, email, user ID, picture and Roles) above the claims
///   Auth0 sent for their sign-in. It reads only their own claims and changes nothing.
/// </summary>
public sealed partial class ProfilePage
{
	private const string NoName = "No name";

	private const string NoEmail = "No email";

	private const string NoRoles = "No Roles";

	private const string PictureAlt = "Profile picture";

	// A fallback reads as secondary text, so it doesn't pass for a value.
	private const string FallbackTextClass = "text-slate-600 dark:text-slate-300";

	// Fixed in size and never shrinking in the flex row, whatever is inside: the picture, a broken one or the
	// placeholder.
	private const string PictureBoxClass =
		"size-16 shrink-0 overflow-hidden rounded-full border border-accent-200 bg-accent-100 " +
		"dark:border-accent-700 dark:bg-accent-800";

	private IReadOnlyList<Claim> _claims = [];

	private ProfileSummary _summary = ProfileSummary.Empty;

	[CascadingParameter]
	private Task<AuthenticationState>? AuthenticationStateTask { get; set; }

	/// <inheritdoc />
	protected override async Task OnInitializedAsync()
	{
		if (AuthenticationStateTask is not null)
		{
			AuthenticationState authenticationState = await AuthenticationStateTask.ConfigureAwait(true);
			_claims = [.. authenticationState.User.Claims];
			_summary = ProfileSummary.From(authenticationState.User);
		}
	}

	private static string? TextClass(string? value)
	{
		return value is null ? FallbackTextClass : null;
	}
}
