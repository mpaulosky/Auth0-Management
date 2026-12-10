// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersPageTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

using System.Net;
using System.Text.RegularExpressions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;

using UI.Components.Features.Authentication;
using UI.Components.Features.Users;
using UI.InMemory;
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
		InMemoryTenant tenant = SeededTenant();
		using HttpClient client = CreateClient(tenant, new WebApplicationFactoryClientOptions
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
		tenant.Calls.Should().BeEmpty();
	}

	[Fact]
	public async Task GetUsers_UserWithoutAdminRole_ReturnsForbiddenWithoutCallingManagementApi()
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();
		using HttpClient client = CreateClient(tenant);
		client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeaderName, "a-user");
		client.DefaultRequestHeaders.Add(TestAuthHandler.RoleClaimHeaderName, "User");

		// Act
		HttpResponseMessage response =
			await client.GetAsync(new Uri(UsersPath, UriKind.Relative), TestContext.Current.CancellationToken);
		string html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
		html.Should().Contain("Access denied");
		tenant.Calls.Should().BeEmpty();
	}

	// The page's title and heading are server-rendered, but its Users list isn't prerendered: the first HTML holds only
	// the marker the circuit starts the list from, so the Users load once, in the circuit, instead of once while
	// prerendering and again when the circuit starts.
	[Fact]
	public async Task GetUsers_Admin_ReturnsOkWithInteractivePageWithoutLoadingUsers()
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();
		using HttpClient client = CreateClient(tenant);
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
		tenant.Calls.Should().BeEmpty();
	}

	// The list isn't prerendered, so without the page's own message the Users card would hold only its title until the
	// circuit renders the list, and for good if the circuit never starts.
	[Fact]
	public async Task GetUsers_Admin_FirstHtmlShowsLoadingMessageInUsersCard()
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();
		using HttpClient client = CreateClient(tenant);
		AddAdminHeaders(client);

		// Act
		HttpResponseMessage response =
			await client.GetAsync(new Uri(UsersPath, UriKind.Relative), TestContext.Current.CancellationToken);
		string html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		string decoded = WebUtility.HtmlDecode(html);
		Match heading = Regex.Match(decoded, @"<h2[^>]*>\s*Users\s*</h2>");
		heading.Success.Should().BeTrue("the page has a Users card");
		string afterHeading = decoded[(heading.Index + heading.Length)..];
		int cardEnd = afterHeading.IndexOf("</section>", StringComparison.Ordinal);
		cardEnd.Should().BeGreaterThanOrEqualTo(0, "the Users card ends with </section>");
		string usersCard = afterHeading[..cardEnd];
		usersCard.Should().MatchRegex(@"<p[^>]*>\s*Loading the Users list…\s*</p>");
		int message = usersCard.IndexOf("Loading the Users list…", StringComparison.Ordinal);
		usersCard[message..].Should().MatchRegex("<!--Blazor:[^>]*\"type\":\"server\"",
			"the list's server marker follows the loading message");
		decoded.Should().NotContain("Loading Users…");
		tenant.Calls.Should().BeEmpty();
	}

	[Fact]
	public async Task GetAdmin_Admin_ReturnsNotFound()
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();
		using HttpClient client = CreateClient(tenant);
		AddAdminHeaders(client);

		// Act
		HttpResponseMessage response =
			await client.GetAsync(new Uri("/admin", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NotFound);
	}

	// A visit is the page's HTML and then its circuit: the Users and Roles load once, in the circuit.
	[Fact]
	public async Task StartCircuit_AdminVisitsUsers_ListsUsersAndRolesOnce()
	{
		// Arrange
		using CancellationTokenSource timeout =
			CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
		timeout.CancelAfter(TimeSpan.FromSeconds(30));
		InMemoryTenant tenant = SeededTenant();
		WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
			builder.ConfigureTestServices(services => services.AddSingleton<IManagementApi>(tenant)));
		using HttpClient client = factory.CreateClient();
		AddAdminHeaders(client);
		Uri pageUri = new(client.BaseAddress!, UsersPath); // CreateClient always sets BaseAddress.
		string html = await client.GetStringAsync(pageUri, timeout.Token);
		await using BlazorCircuitClient circuit = await BlazorCircuitClient.ConnectAsync(factory.Server, headers =>
		{
			headers.Append(TestAuthHandler.UserHeaderName, "an-admin");
			headers.Append(TestAuthHandler.RoleClaimHeaderName, "Admin");
		}, timeout.Token);

		// Act
		string? circuitId = await circuit.StartCircuitAsync(client.BaseAddress!, pageUri, timeout.Token);
		await circuit.AddRootComponentsAsync(html, timeout.Token);
		await circuit.WaitForRenderBatchHoldingAsync("grace@example.com", timeout.Token);

		// Assert
		circuitId.Should().NotBeNullOrEmpty();
		CountOf(tenant, ManagementApiCall.ListUsers).Should().Be(1, "the circuit lists the Users once per visit");
		CountOf(tenant, ManagementApiCall.ListRoles).Should().Be(1, "the circuit lists the Roles once per visit");
	}

	// Each circuit has its own DI scope, so only a cache shared across circuits saves the second visit's calls.
	[Fact]
	public async Task StartCircuit_AdminVisitsUsersTwiceWithinCacheTime_ListsUsersAndRolesOnce()
	{
		// Arrange
		using CancellationTokenSource timeout =
			CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
		timeout.CancelAfter(TimeSpan.FromSeconds(30));
		InMemoryTenant tenant = SeededTenant();
		WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
			builder.ConfigureTestServices(services => services.AddSingleton<IManagementApi>(tenant)));
		using HttpClient client = factory.CreateClient();
		AddAdminHeaders(client);
		Uri pageUri = new(client.BaseAddress!, UsersPath); // CreateClient always sets BaseAddress.

		// Act
		for (int visit = 0; visit < 2; visit++)
		{
			string html = await client.GetStringAsync(pageUri, timeout.Token);
			await using BlazorCircuitClient circuit = await BlazorCircuitClient.ConnectAsync(factory.Server, headers =>
			{
				headers.Append(TestAuthHandler.UserHeaderName, "an-admin");
				headers.Append(TestAuthHandler.RoleClaimHeaderName, "Admin");
			}, timeout.Token);
			await circuit.StartCircuitAsync(client.BaseAddress!, pageUri, timeout.Token);
			await circuit.AddRootComponentsAsync(html, timeout.Token);
			await circuit.WaitForRenderBatchHoldingAsync("grace@example.com", timeout.Token);
		}

		// Assert
		CountOf(tenant, ManagementApiCall.ListUsers).Should().Be(1, "the second visit reads the Users from the cache");
		CountOf(tenant, ManagementApiCall.ListRoles).Should().Be(1, "the second visit reads the Roles from the cache");
	}

	private static void AddAdminHeaders(HttpClient client)
	{
		client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeaderName, "an-admin");
		client.DefaultRequestHeaders.Add(TestAuthHandler.RoleClaimHeaderName, "Admin");
	}

	private static int CountOf(InMemoryTenant tenant, ManagementApiCall call)
	{
		return tenant.Calls.Count(recorded => recorded.Call == call);
	}

	private HttpClient CreateClient(InMemoryTenant tenant, WebApplicationFactoryClientOptions? options = null)
	{
		WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
			builder.ConfigureTestServices(services => services.AddSingleton<IManagementApi>(tenant)));

		return factory.CreateClient(options ?? new WebApplicationFactoryClientOptions());
	}

	// Ada holds Admin and Viewer and Grace holds Viewer, so a visit renders both Users and a refused request has a Tenant
	// it could have read.
	private static InMemoryTenant SeededTenant()
	{
		return new InMemoryTenant()
			.AddUser(new UserSummary("auth0|ada", "Ada Lovelace", "ada@example.com"))
			.AddUser(new UserSummary("auth0|grace", "Grace Hopper", "grace@example.com"))
			.AddRole(new RoleSummary("rol_admin", "Admin"))
			.AddRole(new RoleSummary("rol_viewer", "Viewer"))
			.AddMember("rol_admin", "auth0|ada")
			.AddMember("rol_viewer", "auth0|ada")
			.AddMember("rol_viewer", "auth0|grace");
	}
}
