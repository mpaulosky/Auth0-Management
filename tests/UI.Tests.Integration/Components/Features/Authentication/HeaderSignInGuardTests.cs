// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     HeaderSignInGuardTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Integration
// =============================================

using System.Net;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;

using UI.Components.Features.Authentication;
using UI.Tests.Integration.Fixtures;

namespace UI.Tests.Integration.Components.Features.Authentication;

/// <summary>
///   Guards that no code in the app (middleware, an <c>IClaimsTransformation</c> or anything else that sets
///   <c>HttpContext.User</c>) signs a caller in from <see cref="TestAuthHandler" />'s request headers once the handler
///   itself is gone.
/// </summary>
public class HeaderSignInGuardTests : IClassFixture<NoTestAuthWebApplicationFactory>
{
	private const string AlternateRoleClaimType = "https://auth0-management-app/roles";

	private readonly NoTestAuthWebApplicationFactory _factory;

	public HeaderSignInGuardTests(NoTestAuthWebApplicationFactory factory)
	{
		ArgumentNullException.ThrowIfNull(factory);

		_factory = factory;
	}

	public static TheoryData<string, string?, string?> ProtectedPageHeaderSets
	{
		get
		{
			TheoryData<string, string?, string?> data = [];
			foreach (string path in new[] { "/profile", "/admin/users" })
			{
				data.Add(path, null, null);
				data.Add(path, "Admin", null);
				data.Add(path, "Admin", AlternateRoleClaimType);
				data.Add(path, "[\"User\",\"Admin\"]", null);
			}

			return data;
		}
	}

	[Theory]
	[MemberData(nameof(ProtectedPageHeaderSets))]
	public async Task GetProtectedPage_TestAuthHeadersWithoutTestAuthHandler_IsChallengedLikeAVisitor(string path,
		string? roleClaimValue, string? roleClaimType)
	{
		// Arrange
		using HttpClient client =
			_factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
		AddTestAuthHeaders(client, roleClaimValue, roleClaimType);

		// Act
		HttpResponseMessage response =
			await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Found);
		Uri? location = response.Headers.Location;
		location.Should().NotBeNull();
		string locationText = location!.OriginalString;
		locationText.Should().StartWith(AuthenticationEndpoints.LoginPath + "?");
		Dictionary<string, StringValues> query =
			QueryHelpers.ParseQuery(locationText[locationText.IndexOf('?', StringComparison.Ordinal)..]);
		query["returnUrl"].ToString().Should().Be(path);
	}

	[Fact]
	public async Task GetHome_TestAuthHeadersWithoutTestAuthHandler_ShowsVisitorNavBar()
	{
		// Arrange
		using HttpClient client = _factory.CreateClient();
		AddTestAuthHeaders(client, "Admin", null);

		// Act
		HttpResponseMessage response =
			await client.GetAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);
		string html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		html.Should().Contain("Log in");
		html.Should().NotContain("Log out");
		html.Should().NotContain("Welcome!");
	}

	private static void AddTestAuthHeaders(HttpClient client, string? roleClaimValue, string? roleClaimType)
	{
		client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeaderName, "a-user");

		if (roleClaimValue is not null)
		{
			client.DefaultRequestHeaders.Add(TestAuthHandler.RoleClaimHeaderName, roleClaimValue);
		}

		if (roleClaimType is not null)
		{
			client.DefaultRequestHeaders.Add(TestAuthHandler.RoleClaimTypeHeaderName, roleClaimType);
		}
	}
}
