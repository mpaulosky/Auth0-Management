// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     PreviewAuthenticationHandler.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Preview
// =============================================

using System.Security.Claims;
using System.Text.Encodings.Web;

using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using UI.Components.Features.Authentication;

namespace UI.Preview;

// A browser holding the preview cookie is the made-up Admin; without it, a Visitor.
#pragma warning disable CA1812 // Created by the authentication system.
internal sealed class PreviewAuthenticationHandler(
	IOptionsMonitor<AuthenticationSchemeOptions> options,
	ILoggerFactory logger,
	UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
#pragma warning restore CA1812
{
	public const string SchemeName = "Preview";
	public const string CookieName = "preview-admin";

	protected override Task<AuthenticateResult> HandleAuthenticateAsync()
	{
		if (!Request.Cookies.ContainsKey(CookieName))
		{
			return Task.FromResult(AuthenticateResult.NoResult());
		}

		ClaimsIdentity identity = new(
		[
			new Claim(ClaimTypes.NameIdentifier, PreviewManagementApi.AdminId),
			new Claim("name", PreviewManagementApi.AdminName),
			new Claim(Auth0Options.DefaultRoleClaimType, "Admin"),
		], SchemeName);

		return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
	}
}
