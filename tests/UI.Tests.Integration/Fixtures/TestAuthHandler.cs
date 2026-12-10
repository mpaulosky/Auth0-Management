// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     TestAuthHandler.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

using System.Text.Encodings.Web;

using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

using UI.Components.Features.Authentication;
using UI.InMemory;

namespace UI.Tests.Integration.Fixtures;

/// <summary>
///   Authenticates test requests from the <see cref="UserHeaderName" />, <see cref="RoleClaimHeaderName" /> and
///   optional <see cref="RoleClaimTypeHeaderName" /> headers, standing in for an Auth0 cookie session so integration
///   tests can drive every caller shape without a real tenant. <see cref="InMemorySignInHandler" /> builds the principal, as
///   preview's sign-in does, and leaves mapping the role claim to the app's own <see cref="RoleClaimsTransformation" />.
/// </summary>
internal sealed class TestAuthHandler : InMemorySignInHandler
{
	/// <summary>
	///   The scheme name this handler registers under.
	/// </summary>
	public const string SchemeName = "Test";

	/// <summary>
	///   The header that names the signed-in test user. Its absence means the caller is a Visitor.
	/// </summary>
	public const string UserHeaderName = "X-Test-User";

	/// <summary>
	///   A repeatable header whose each value becomes one role claim, verbatim (a single role, or a JSON array of roles
	///   as one value). The claim's type comes from the <see cref="RoleClaimTypeHeaderName" /> header, or
	///   <see cref="Auth0Options.DefaultRoleClaimType" /> when that header is absent.
	/// </summary>
	public const string RoleClaimHeaderName = "X-Test-Role-Claim";

	/// <summary>
	///   An optional header naming the claim type for the <see cref="RoleClaimHeaderName" /> values. When it's absent,
	///   they come under <see cref="Auth0Options.DefaultRoleClaimType" />.
	/// </summary>
	public const string RoleClaimTypeHeaderName = "X-Test-Role-Claim-Type";

	/// <summary>
	///   Initializes a new instance of <see cref="TestAuthHandler" />.
	/// </summary>
	public TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
		UrlEncoder encoder) : base(options, logger, encoder)
	{
	}

	/// <inheritdoc />
	protected override InMemoryUser? FindUser()
	{
		if (!Request.Headers.TryGetValue(UserHeaderName, out StringValues userName) || string.IsNullOrEmpty(userName))
		{
			return null;
		}

		string roleClaimType = Request.Headers.TryGetValue(RoleClaimTypeHeaderName, out StringValues claimType) &&
			!string.IsNullOrEmpty(claimType)
				? claimType.ToString()
				: Auth0Options.DefaultRoleClaimType;

		return new InMemoryUser(userName.ToString(), userName.ToString(), roleClaimType,
			[.. Request.Headers[RoleClaimHeaderName].OfType<string>()]);
	}
}
