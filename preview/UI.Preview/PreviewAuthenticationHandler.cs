// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     PreviewAuthenticationHandler.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Preview
// =============================================

using System.Text.Encodings.Web;

using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using UI.Components.Features.Authentication;
using UI.InMemory;

namespace UI.Preview;

// A browser holding the preview cookie is the made-up Admin; without it, a Visitor.
#pragma warning disable CA1812 // Created by the authentication system.
internal sealed class PreviewAuthenticationHandler(
	IOptionsMonitor<AuthenticationSchemeOptions> options,
	ILoggerFactory logger,
	UrlEncoder encoder) : InMemorySignInHandler(options, logger, encoder)
#pragma warning restore CA1812
{
	public const string SchemeName = "Preview";
	public const string CookieName = "preview-admin";

	protected override InMemoryUser? FindUser()
	{
		return Request.Cookies.ContainsKey(CookieName)
			? new InMemoryUser(PreviewManagementApi.AdminId, PreviewManagementApi.AdminName, Auth0Options.DefaultRoleClaimType,
				["Admin"])
			: null;
	}
}
