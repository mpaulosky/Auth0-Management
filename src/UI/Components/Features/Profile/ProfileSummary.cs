// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ProfileSummary.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using System.Security.Claims;

namespace UI.Components.Features.Profile;

/// <summary>
///   What the Profile page's summary shows of the signed-in User, read from their own claims and nothing else.
/// </summary>
/// <param name="Name">The User's name, or <see langword="null" /> when they have none.</param>
/// <param name="Email">The User's email, or <see langword="null" /> when they have none.</param>
/// <param name="UserId">The User's identifier in the Tenant, or <see langword="null" /> when they have none.</param>
/// <param name="Picture">
///   The User's picture, an absolute <c>https</c> URL, or <see langword="null" /> when they have none the page may
///   load.
/// </param>
/// <param name="Roles">The User's Roles, in claim order.</param>
public sealed record ProfileSummary(
	string? Name,
	string? Email,
	string? UserId,
	Uri? Picture,
	IReadOnlyList<string> Roles)
{
	/// <summary>The OIDC standard <c>name</c> claim type, which Auth0's sign-in leaves under its literal type.</summary>
	public const string NameClaimType = "name";

	/// <summary>The OIDC standard <c>email</c> claim type, for a principal whose claims weren't mapped.</summary>
	public const string EmailClaimType = "email";

	/// <summary>The OIDC standard <c>sub</c> claim type, for a principal whose claims weren't mapped.</summary>
	public const string SubjectClaimType = "sub";

	/// <summary>The OIDC standard <c>picture</c> claim type: the URL of the User's picture.</summary>
	public const string PictureClaimType = "picture";

	/// <summary>A summary with nothing in it, for before the User is known.</summary>
	public static ProfileSummary Empty { get; } = new(null, null, null, null, []);

	/// <summary>
	///   Reads the summary from a principal's claims. A claim whose value is empty or whitespace counts as missing.
	/// </summary>
	/// <param name="user">The signed-in principal.</param>
	/// <returns>The summary, with <see langword="null" /> for each value the claims don't carry.</returns>
	public static ProfileSummary From(ClaimsPrincipal user)
	{
		ArgumentNullException.ThrowIfNull(user);

		// The OIDC handler's inbound claim mapping renames the ID token's "email" and "sub" claims to ClaimTypes.Email and
		// ClaimTypes.NameIdentifier, so each is looked up both ways, the mapped type first.
		// The Roles are only the ClaimTypes.Role claims, which RoleClaimsTransformation maps from the configured role
		// claim: no other claim counts, whatever its type ends in.
		return new ProfileSummary(
			FirstValue(user, NameClaimType),
			FirstValue(user, ClaimTypes.Email, EmailClaimType),
			FirstValue(user, ClaimTypes.NameIdentifier, SubjectClaimType),
			HttpsUrlOrNull(FirstValue(user, PictureClaimType)),
			[.. user.FindAll(ClaimTypes.Role).Select(claim => claim.Value).Where(role => !string.IsNullOrWhiteSpace(role))]);
	}

	private static string? FirstValue(ClaimsPrincipal user, params ReadOnlySpan<string> claimTypes)
	{
		foreach (string claimType in claimTypes)
		{
			string? value = user.FindAll(claimType)
				.Select(claim => claim.Value)
				.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
			if (value is not null)
			{
				return value.Trim();
			}
		}

		return null;
	}

	// The picture's URL comes from the ID token, so the page loads it only over https from an absolute URL: never a
	// script or data URL, a plain-http one or a path on this app. On Linux a rooted path parses as an absolute file
	// URI, which the scheme check also turns away.
	private static Uri? HttpsUrlOrNull(string? value)
	{
		return Uri.TryCreate(value, UriKind.Absolute, out Uri? url) && url.Scheme == Uri.UriSchemeHttps ? url : null;
	}
}
