// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     PreviewHostTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

using System.Net;
using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.Extensions.DependencyInjection;

using UI.Components.Features.Users;
using UI.Preview;

namespace UI.Tests.Integration.Preview;

/// <summary>
///   The preview host is what the Workshop's screenshot and UX reviews look at, so it has to show Admin pages without an
///   Auth0 Tenant.
/// </summary>
public class PreviewHostTests
{
	[Fact]
	public async Task GetUsers_Browser_IsSignedInAsAdminAndGetsThePage()
	{
		// Arrange
		await using PreviewHost host = PreviewHost.Start(0);
		using HttpClientHandler handler = new() { CookieContainer = new CookieContainer(), CheckCertificateRevocationList = true };
		using HttpClient browser = new(handler) { BaseAddress = host.Address };

		// Act
		using HttpResponseMessage response = await browser.GetAsync(new Uri("/admin/users", UriKind.Relative),
			TestContext.Current.CancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		response.RequestMessage!.RequestUri!.AbsolutePath.Should().Be("/admin/users");
		(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
			.Should().Contain("<title>Manage Roles</title>");
	}

	[Fact]
	public async Task GetHome_Browser_StaysAVisitor()
	{
		// Arrange
		await using PreviewHost host = PreviewHost.Start(0);
		using HttpClient browser = new() { BaseAddress = host.Address };

		// Act
		string html = await browser.GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		html.Should().Contain("authentication/login?returnUrl=").And.NotContain("authentication/logout");
	}

	[Fact]
	public async Task Start_AnyPort_ListensOnlyOnLoopbackWithMadeUpUsers()
	{
		// Arrange
		await using PreviewHost host = PreviewHost.Start(0);
		IManagementApi managementApi = host.Services.GetRequiredService<IManagementApi>();

		// Act
		var users = await managementApi.ListUsersAsync(TestContext.Current.CancellationToken);

		// Assert
		host.Address.Host.Should().Be("127.0.0.1");
		users.Value.Should().NotBeEmpty().And.OnlyContain(user => user.Email == null || user.Email.EndsWith(".example"));
	}

	[Fact]
	public async Task ListUserRolesAsync_PreviewAdmin_IncludesAdminRole()
	{
		// Arrange
		await using PreviewHost host = PreviewHost.Start(0);
		IManagementApi managementApi = host.Services.GetRequiredService<IManagementApi>();

		// Act
		Result<IReadOnlyList<RoleSummary>> roles = await managementApi.ListUserRolesAsync(PreviewManagementApi.AdminId,
			TestContext.Current.CancellationToken);

		// Assert
		roles.Success.Should().BeTrue();
		roles.Value.Should().Contain(role => role.Name == "Admin");
	}

	[Theory]
	[InlineData("assign")]
	[InlineData("remove")]
	public async Task AssignRoleAsyncAndRemoveRoleAsync_PreviewUser_ChangeShowsInRoleMembers(string change)
	{
		// Arrange
		await using PreviewHost host = PreviewHost.Start(0);
		IManagementApi managementApi = host.Services.GetRequiredService<IManagementApi>();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		// Alan holds no Role and Ada is an Admin, so each change shows against the made-up data.
		string userId = change == "assign" ? "auth0|noroles" : "auth0|ada";
		string roleId = change == "assign" ? "rol_editor" : "rol_admin";

		// Act
		Result result = change == "assign"
			? await managementApi.AssignRoleAsync(userId, roleId, cancellationToken)
			: await managementApi.RemoveRoleAsync(userId, roleId, cancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		Result<IReadOnlyList<UserSummary>> members = await managementApi.ListRoleMembersAsync(roleId, cancellationToken);
		bool isMember = members.Value!.Any(member => member.Id == userId);
		isMember.Should().Be(change == "assign");
		await using PreviewHost otherHost = PreviewHost.Start(0);
		IManagementApi otherManagementApi = otherHost.Services.GetRequiredService<IManagementApi>();
		Result<IReadOnlyList<UserSummary>> otherMembers =
			await otherManagementApi.ListRoleMembersAsync(roleId, cancellationToken);
		otherMembers.Value!.Any(member => member.Id == userId).Should()
			.Be(change == "remove", "each instance keeps its own copy of the made-up memberships");
	}

	// Alan holds no Role and Ada holds Viewer, so assigning Editor to Alan and removing Viewer from Ada both change
	// something.
	[Theory]
	[InlineData("assign")]
	[InlineData("remove")]
	public async Task ChangeRoleHandler_PreviewAdmin_PassesTheTenantAdminCheckAndChanges(string change)
	{
		// Arrange
		await using PreviewHost host = PreviewHost.Start(0);
		await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
		ChangeRoleHandler handler = scope.ServiceProvider.GetRequiredService<ChangeRoleHandler>();
		ChangeRoleCommand command = change == "assign"
			? new ChangeRoleCommand("auth0|noroles", "rol_editor", RoleChange.Assign)
			: new ChangeRoleCommand("auth0|ada", "rol_viewer", RoleChange.Remove);
		// The made-up Admin as the app sees them once the role claim is mapped to ClaimTypes.Role.
		ClaimsPrincipal admin = new(new ClaimsIdentity(
		[
			new Claim(ClaimTypes.NameIdentifier, PreviewManagementApi.AdminId),
			new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole),
		], PreviewAuthenticationHandler.SchemeName));

		// Act
		Result result = await handler.HandleAsync(command, admin, TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
	}

	[Theory]
	[InlineData("assign")]
	[InlineData("remove")]
	public async Task GetUsersHandler_AfterRoleChangeToReloadFailsUser_FailsAsUnavailable(string change)
	{
		// Arrange
		await using PreviewHost host = PreviewHost.Start(0);
		await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
		GetUsersHandler getUsers = scope.ServiceProvider.GetRequiredService<GetUsersHandler>();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		(await getUsers.HandleAsync(new GetUsersQuery(), cancellationToken)).Success.Should().BeTrue();
		Result changed = await ChangeRoleAsync(scope.ServiceProvider, change, PreviewManagementApi.ReloadFailsUserId,
			ReloadFailsRoleId(change), cancellationToken);
		changed.Success.Should().BeTrue();

		// Act
		Result<UsersAndRoles> reload = await getUsers.HandleAsync(new GetUsersQuery(), cancellationToken);

		// Assert
		reload.Failure.Should().BeTrue();
		reload.Error!.Code.Should().Be(ManagementApiErrors.Unavailable);
	}

	[Fact]
	public async Task GetUsersHandler_AfterRemovingUnheldRoleFromReloadFailsUser_FailsAsUnavailable()
	{
		// Arrange
		await using PreviewHost host = PreviewHost.Start(0);
		await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
		GetUsersHandler getUsers = scope.ServiceProvider.GetRequiredService<GetUsersHandler>();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		(await getUsers.HandleAsync(new GetUsersQuery(), cancellationToken)).Success.Should().BeTrue();
		Result removed = await ChangeRoleAsync(scope.ServiceProvider, "remove", PreviewManagementApi.ReloadFailsUserId,
			"rol_editor", cancellationToken);
		removed.Success.Should().BeTrue();

		// Act
		Result<UsersAndRoles> reload = await getUsers.HandleAsync(new GetUsersQuery(), cancellationToken);

		// Assert
		reload.Failure.Should().BeTrue();
		reload.Error!.Code.Should().Be(ManagementApiErrors.Unavailable);
	}

	[Theory]
	[InlineData("assign")]
	[InlineData("remove")]
	public async Task GetUsersHandler_LoadAfterTheFailedReload_ShowsTheRoleChange(string change)
	{
		// Arrange
		await using PreviewHost host = PreviewHost.Start(0);
		await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
		GetUsersHandler getUsers = scope.ServiceProvider.GetRequiredService<GetUsersHandler>();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		(await ChangeRoleAsync(scope.ServiceProvider, change, PreviewManagementApi.ReloadFailsUserId,
			ReloadFailsRoleId(change), cancellationToken)).Success.Should().BeTrue();
		(await getUsers.HandleAsync(new GetUsersQuery(), cancellationToken)).Failure.Should().BeTrue();

		// Act
		Result<UsersAndRoles> load = await getUsers.HandleAsync(new GetUsersQuery(), cancellationToken);

		// Assert
		load.Success.Should().BeTrue();
		UserWithRoles user = load.Value!.Users.Single(candidate => candidate.Id == PreviewManagementApi.ReloadFailsUserId);
		if (change == "assign")
		{
			user.Roles.Should().Contain("Editor");
		}
		else
		{
			user.Roles.Should().NotContain("Viewer");
		}
	}

	[Theory]
	[InlineData("auth0|noroles", "assign", "rol_editor", "Editor")]
	[InlineData("auth0|ada", "remove", "rol_viewer", "Viewer")]
	public async Task GetUsersHandler_AfterRoleChangeToAnotherPreviewUser_Succeeds(string userId, string change,
		string roleId, string roleName)
	{
		// Arrange
		await using PreviewHost host = PreviewHost.Start(0);
		await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
		GetUsersHandler getUsers = scope.ServiceProvider.GetRequiredService<GetUsersHandler>();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		(await getUsers.HandleAsync(new GetUsersQuery(), cancellationToken)).Success.Should().BeTrue();
		(await ChangeRoleAsync(scope.ServiceProvider, change, userId, roleId, cancellationToken)).Success.Should()
			.BeTrue();

		// Act
		Result<UsersAndRoles> reload = await getUsers.HandleAsync(new GetUsersQuery(), cancellationToken);

		// Assert
		reload.Success.Should().BeTrue();
		UserWithRoles user = reload.Value!.Users.Single(candidate => candidate.Id == userId);
		if (change == "assign")
		{
			user.Roles.Should().Contain(roleName);
		}
		else
		{
			user.Roles.Should().NotContain(roleName);
		}
	}

	[Theory]
	[InlineData("none")]
	[InlineData("failed change")]
	public async Task GetUsersHandler_NoSuccessfulChangeToReloadFailsUser_SucceedsAndListsThem(string change)
	{
		// Arrange
		await using PreviewHost host = PreviewHost.Start(0);
		await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
		GetUsersHandler getUsers = scope.ServiceProvider.GetRequiredService<GetUsersHandler>();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		if (change == "failed change")
		{
			Result failed = await ChangeRoleAsync(scope.ServiceProvider, "assign", PreviewManagementApi.ReloadFailsUserId,
				"rol_unknown", cancellationToken);
			failed.Error!.Code.Should().Be(ManagementApiErrors.RoleNotFound);
		}

		// Act
		Result<UsersAndRoles> load = await getUsers.HandleAsync(new GetUsersQuery(), cancellationToken);

		// Assert
		load.Success.Should().BeTrue();
		load.Value!.Users.Should().Contain(user => user.Id == PreviewManagementApi.ReloadFailsUserId);
	}

	[Theory]
	[InlineData("assign", "rol_editor")]
	[InlineData("remove", "rol_viewer")]
	public async Task GetUsersHandler_AfterFailedChangeToChangeFailsUser_ShowsTheirRolesUnchanged(string change,
		string roleId)
	{
		// Arrange
		await using PreviewHost host = PreviewHost.Start(0);
		await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
		GetUsersHandler getUsers = scope.ServiceProvider.GetRequiredService<GetUsersHandler>();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		Result changed = await ChangeRoleAsync(scope.ServiceProvider, change, PreviewManagementApi.ChangeFailsUserId,
			roleId, cancellationToken);
		changed.Error!.Code.Should().Be(ManagementApiErrors.RateLimited);

		// Act
		Result<UsersAndRoles> load = await getUsers.HandleAsync(new GetUsersQuery(), cancellationToken);

		// Assert
		load.Success.Should().BeTrue();
		load.Value!.Users.Single(user => user.Id == PreviewManagementApi.ChangeFailsUserId).Roles.Should()
			.Equal("Viewer");
	}

	[Theory]
	[InlineData("http://127.0.0.1:5102", true, 5102)]
	[InlineData("http://localhost:5102", true, 5102)]
	[InlineData("http://0.0.0.0:5102", false, 0)]
	[InlineData("http://192.168.1.10:5102", false, 0)]
	[InlineData("http://*:5102", false, 0)]
	[InlineData(null, false, 0)]
	public void TryGetLoopbackPort_Urls_AcceptsOnlyLoopback(string? urls, bool accepted, int port)
	{
		// Act
		bool result = PreviewAddress.TryGetLoopbackPort(urls, out int actual);

		// Assert
		result.Should().Be(accepted);
		actual.Should().Be(port);
	}

	// The reload-fails User holds Viewer and not Editor, so assigning Editor and removing Viewer both change them.
	private static string ReloadFailsRoleId(string change) => change == "assign" ? "rol_editor" : "rol_viewer";

	// Changes a Role through the app's handler, as the made-up Admin, so the Users page's cache is cleared as it is
	// after a change on the page.
	private static Task<Result> ChangeRoleAsync(IServiceProvider services, string change, string userId, string roleId,
		CancellationToken cancellationToken)
	{
		ClaimsPrincipal admin = new(new ClaimsIdentity(
		[
			new Claim(ClaimTypes.NameIdentifier, PreviewManagementApi.AdminId),
			new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole),
		], PreviewAuthenticationHandler.SchemeName));

		RoleChange roleChange = change == "assign" ? RoleChange.Assign : RoleChange.Remove;

		return services.GetRequiredService<ChangeRoleHandler>()
			.HandleAsync(new ChangeRoleCommand(userId, roleId, roleChange), admin, cancellationToken);
	}
}
