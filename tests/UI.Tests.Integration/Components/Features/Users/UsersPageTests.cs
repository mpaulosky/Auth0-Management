// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersPageTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Integration
// =============================================

using System.Net;

using Domain.Abstractions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;

using UI.Components.Features.Authentication;
using UI.Components.Features.Users;
using UI.Tests.Integration.Fixtures;

namespace UI.Tests.Integration.Components.Features.Users;

public class UsersPageTests : IClassFixture<UiWebApplicationFactory>
{
	private const string UsersPath = "/admin/users";

	private readonly UiWebApplicationFactory _factory;

	public UsersPageTests(UiWebApplicationFactory factory)
	{
		ArgumentNullException.ThrowIfNull(factory);

		_factory = factory;
	}

	[Fact]
	public async Task GetUsers_Visitor_IsChallengedBackToUsers()
	{
		// Arrange
		RecordingManagementApi managementApi = new();
		using HttpClient client = CreateClient(managementApi, new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false,
		});

		// Act
		HttpResponseMessage response =
			await client.GetAsync(new Uri(UsersPath, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Found);
		Uri? location = response.Headers.Location;
		location.Should().NotBeNull();
		string locationText = location!.OriginalString;
		locationText.Should().StartWith(AuthenticationEndpoints.LoginPath + "?");
		Dictionary<string, StringValues> query =
			QueryHelpers.ParseQuery(locationText[locationText.IndexOf('?', StringComparison.Ordinal)..]);
		query["returnUrl"].ToString().Should().Be(UsersPath);
		managementApi.Calls.Should().Be(0);
	}

	[Fact]
	public async Task GetUsers_UserWithoutAdminRole_ReturnsForbiddenWithoutCallingManagementApi()
	{
		// Arrange
		RecordingManagementApi managementApi = new();
		using HttpClient client = CreateClient(managementApi);
		client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeaderName, "a-user");
		client.DefaultRequestHeaders.Add(TestAuthHandler.RoleClaimHeaderName, "User");

		// Act
		HttpResponseMessage response =
			await client.GetAsync(new Uri(UsersPath, UriKind.Relative), TestContext.Current.CancellationToken);
		string html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
		html.Should().Contain("Access denied");
		managementApi.Calls.Should().Be(0);
	}

	[Fact]
	public async Task GetUsers_Admin_ReturnsOkListingUsersInteractively()
	{
		// Arrange
		RecordingManagementApi managementApi = new();
		using HttpClient client = CreateClient(managementApi);
		AddAdminHeaders(client);

		// Act
		HttpResponseMessage response =
			await client.GetAsync(new Uri(UsersPath, UriKind.Relative), TestContext.Current.CancellationToken);
		string html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		html.Should().Contain("Ada Lovelace").And.Contain("ada@example.com");
		html.Should().Contain("Grace Hopper").And.Contain("grace@example.com");
		html.Should().MatchRegex(">\\s*Admin\\s*</span>").And.MatchRegex(">\\s*Viewer\\s*</span>");
		html.Should().MatchRegex("<!--Blazor:[^>]*\"type\":\"server\"");
		managementApi.Calls.Should().BePositive();
	}

	[Fact]
	public async Task GetAdmin_Admin_ReturnsNotFound()
	{
		// Arrange
		RecordingManagementApi managementApi = new();
		using HttpClient client = CreateClient(managementApi);
		AddAdminHeaders(client);

		// Act
		HttpResponseMessage response =
			await client.GetAsync(new Uri("/admin", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NotFound);
	}

	private static void AddAdminHeaders(HttpClient client)
	{
		client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeaderName, "an-admin");
		client.DefaultRequestHeaders.Add(TestAuthHandler.RoleClaimHeaderName, "Admin");
	}

	private HttpClient CreateClient(IManagementApi managementApi, WebApplicationFactoryClientOptions? options = null)
	{
		WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
			builder.ConfigureTestServices(services => services.AddSingleton(managementApi)));

		return factory.CreateClient(options ?? new WebApplicationFactoryClientOptions());
	}

	// This project has no mocking library, so the substitute is written by hand: it serves two Users and two Roles and
	// counts every call, which lets a test prove that a refused request never reached the Management API.
	private sealed class RecordingManagementApi : IManagementApi
	{
		private static readonly UserSummary s_ada = new("auth0|ada", "Ada Lovelace", "ada@example.com");
		private static readonly UserSummary s_grace = new("auth0|grace", "Grace Hopper", "grace@example.com");

		private int _calls;

		public int Calls => Volatile.Read(ref _calls);

		public Task<Result<IReadOnlyList<UserSummary>>> ListUsersAsync(CancellationToken cancellationToken)
		{
			Interlocked.Increment(ref _calls);

			return Task.FromResult(Result.Ok<IReadOnlyList<UserSummary>>([s_ada, s_grace]));
		}

		public Task<Result<IReadOnlyList<RoleSummary>>> ListRolesAsync(CancellationToken cancellationToken)
		{
			Interlocked.Increment(ref _calls);

			return Task.FromResult(Result.Ok<IReadOnlyList<RoleSummary>>(
				[new RoleSummary("rol_admin", "Admin"), new RoleSummary("rol_viewer", "Viewer")]));
		}

		public Task<Result<IReadOnlyList<UserSummary>>> ListRoleMembersAsync(string roleId,
			CancellationToken cancellationToken)
		{
			Interlocked.Increment(ref _calls);
			IReadOnlyList<UserSummary> members = roleId == "rol_admin" ? [s_ada] : [s_ada, s_grace];

			return Task.FromResult(Result.Ok(members));
		}
	}
}
