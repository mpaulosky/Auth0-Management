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

	[Fact]
	public async Task AssignRoleHandler_PreviewAdmin_PassesTheTenantAdminCheckAndAssigns()
	{
		// Arrange
		await using PreviewHost host = PreviewHost.Start(0);
		await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
		AssignRoleHandler handler = scope.ServiceProvider.GetRequiredService<AssignRoleHandler>();
		// The made-up Admin as the app sees them once the role claim is mapped to ClaimTypes.Role.
		ClaimsPrincipal admin = new(new ClaimsIdentity(
		[
			new Claim(ClaimTypes.NameIdentifier, PreviewManagementApi.AdminId),
			new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole),
		], PreviewAuthenticationHandler.SchemeName));

		// Act
		Result result = await handler.HandleAsync(new AssignRoleCommand("auth0|noroles", "rol_editor"), admin,
			TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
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
}
