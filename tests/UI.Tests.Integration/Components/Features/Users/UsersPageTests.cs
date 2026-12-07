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

using Microsoft.AspNetCore.Http;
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

	// The page's title and heading are server-rendered, but its Users list isn't prerendered: the first HTML holds only
	// the marker the circuit starts the list from, so the Users load once, in the circuit, instead of once while
	// prerendering and again when the circuit starts.
	[Fact]
	public async Task GetUsers_Admin_ReturnsOkWithInteractivePageWithoutLoadingUsers()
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
		html.Should().Contain("<title>Manage Roles</title>");
		html.Should().MatchRegex(@"<h1[^>]*>\s*Manage Roles\s*</h1>");
		html.Should().MatchRegex("<!--Blazor:[^>]*\"type\":\"server\"");
		html.Should().NotContain("Ada Lovelace").And.NotContain("Grace Hopper");
		managementApi.Calls.Should().Be(0);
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

	// A visit is the page's HTML and then its circuit. The Users and Roles load once, in the circuit, and that holds up to
	// the largest list the page shows: Auth0's 1,000-User limit, every User with a long ID, name and email and in five
	// Roles. Nothing the size of the list goes from the browser to the hub, so its inbound message limit never applies.
	[Theory]
	[InlineData(2)]
	[InlineData(LargeTenantManagementApi.MaxUsers)]
	public async Task StartCircuit_AdminVisitsUsers_ListsUsersAndRolesOnce(int userCount)
	{
		// Arrange
		using CancellationTokenSource timeout =
			CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
		timeout.CancelAfter(TimeSpan.FromSeconds(30));
		LargeTenantManagementApi managementApi = new(userCount);
		WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
			builder.ConfigureTestServices(services => services.AddSingleton<IManagementApi>(managementApi)));
		using HttpClient client = factory.CreateClient();
		AddAdminHeaders(client);
		Uri pageUri = new(client.BaseAddress!, UsersPath); // CreateClient always sets BaseAddress.
		string html = await client.GetStringAsync(pageUri, timeout.Token);
		int usersLoadsBeforeCircuit = managementApi.UsersLoads;
		await using BlazorCircuitClient circuit = await BlazorCircuitClient.ConnectAsync(factory.Server, headers =>
		{
			headers.Append(TestAuthHandler.UserHeaderName, "an-admin");
			headers.Append(TestAuthHandler.RoleClaimHeaderName, "Admin");
		}, timeout.Token);

		// Act
		string? circuitId = await circuit.StartCircuitAsync(client.BaseAddress!, pageUri, html, timeout.Token);
		await circuit.AddRootComponentsAsync(html, timeout.Token);
		await circuit.WaitForRenderBatchHoldingAsync(LargeTenantManagementApi.EmailOf(userCount - 1), timeout.Token);

		// Assert
		usersLoadsBeforeCircuit.Should().Be(0, "the page's HTML isn't prerendered, so it loads nothing");
		circuitId.Should().NotBeNullOrEmpty();
		managementApi.UsersLoads.Should().Be(1, "the circuit lists the Users once per visit");
		managementApi.RolesLoads.Should().Be(1, "the circuit lists the Roles once per visit");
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

	// A Tenant of up to Auth0's 1,000-User limit, with fields as long as real ones get: an ID in the longest common form
	// (a Google User's), a 64-character name and email, and every User in five Roles with long names.
	private sealed class LargeTenantManagementApi(int userCount) : IManagementApi
	{
		public const int MaxUsers = 1000;

		private const int RoleCount = 5;

		private readonly UserSummary[] _users = [.. Enumerable.Range(0, userCount).Select(index => new UserSummary(
			$"google-oauth2|{index:D21}", $"Maximiliana Alexandrovna Konstantinopoulou-Wetherington {index:D4}",
			EmailOf(index)))];

		private int _usersLoads;

		private int _rolesLoads;

		public int UsersLoads => Volatile.Read(ref _usersLoads);

		public int RolesLoads => Volatile.Read(ref _rolesLoads);

		public static string EmailOf(int index) =>
			$"maximiliana.konstantinopoulou-wetherington.{index:D4}@example.com";

		public Task<Result<IReadOnlyList<UserSummary>>> ListUsersAsync(CancellationToken cancellationToken)
		{
			Interlocked.Increment(ref _usersLoads);

			return Task.FromResult(Result.Ok<IReadOnlyList<UserSummary>>(_users));
		}

		public Task<Result<IReadOnlyList<RoleSummary>>> ListRolesAsync(CancellationToken cancellationToken)
		{
			Interlocked.Increment(ref _rolesLoads);

			return Task.FromResult(Result.Ok<IReadOnlyList<RoleSummary>>([
				.. Enumerable.Range(0, RoleCount).Select(index =>
					new RoleSummary($"rol_{index:D16}", $"Regional Operations Approver {index}")),
			]));
		}

		public Task<Result<IReadOnlyList<UserSummary>>> ListRoleMembersAsync(string roleId,
			CancellationToken cancellationToken) =>
			Task.FromResult(Result.Ok<IReadOnlyList<UserSummary>>(_users));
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
