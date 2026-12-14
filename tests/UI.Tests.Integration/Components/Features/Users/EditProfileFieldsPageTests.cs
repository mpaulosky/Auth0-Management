// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     EditProfileFieldsPageTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

using System.Diagnostics.CodeAnalysis;
using System.Net;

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

public class EditProfileFieldsPageTests : IClassFixture<UiWebApplicationFactory>
{
	private const string AdaPage = "/admin/users/profile-fields?user=auth0%7Cada";

	private readonly UiWebApplicationFactory _factory;

	public EditProfileFieldsPageTests(UiWebApplicationFactory factory)
	{
		ArgumentNullException.ThrowIfNull(factory);

		_factory = factory;
	}

	/// <summary>A caller the page refuses.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum Refused
	{
		Visitor,
		UserWithoutTheAdminRole,
	}

	public static TheoryData<Refused> RefusedCallers => [Refused.Visitor, Refused.UserWithoutTheAdminRole];

	[Theory]
	[MemberData(nameof(RefusedCallers))]
	public async Task GetEditProfileFields_VisitorOrUserWithoutAdminRole_IsRefusedWithoutCallingManagementApi(
		Refused refused)
	{
		// Arrange
		InMemoryTenant tenant = SeededTenant();
		WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
			builder.ConfigureTestServices(services => services.AddSingleton<IManagementApi>(tenant)));
		// A Visitor's redirect to the sign-in is read as it is. A User's refusal is followed, as a browser does, to the
		// Access denied page, which is the one that answers 403.
		using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = refused == Refused.UserWithoutTheAdminRole,
		});
		if (refused == Refused.UserWithoutTheAdminRole)
		{
			client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeaderName, "a-user");
			client.DefaultRequestHeaders.Add(TestAuthHandler.RoleClaimHeaderName, "User");
		}

		// Act
		HttpResponseMessage response =
			await client.GetAsync(new Uri(AdaPage, UriKind.Relative), TestContext.Current.CancellationToken);

		// Assert
		if (refused == Refused.Visitor)
		{
			response.StatusCode.Should().Be(HttpStatusCode.Found);
			string location = response.Headers.Location!.OriginalString;
			location.Should().StartWith(AuthenticationEndpoints.LoginPath + "?");
			Dictionary<string, StringValues> query =
				QueryHelpers.ParseQuery(location[location.IndexOf('?', StringComparison.Ordinal)..]);
			query["returnUrl"].ToString().Should().Be("/admin/users/profile-fields?user=auth0%7Cada");
		}
		else
		{
			response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
		}

		tenant.Calls.Should().BeEmpty();
	}

	// The page takes the User from the query string, which the browser sends escaped: the circuit reads the Profile
	// Fields of the User the link named, with the "|" of their identifier decoded.
	[Fact]
	public async Task StartCircuit_AdminOpensEditProfileFields_ReadsTheUserNamedInTheQuery()
	{
		// Arrange
		using CancellationTokenSource timeout =
			CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
		timeout.CancelAfter(TimeSpan.FromSeconds(30));
		InMemoryTenant tenant = SeededTenant();
		WebApplicationFactory<Program> factory = _factory.WithWebHostBuilder(builder =>
			builder.ConfigureTestServices(services => services.AddSingleton<IManagementApi>(tenant)));
		using HttpClient client = factory.CreateClient();
		client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeaderName, "an-admin");
		client.DefaultRequestHeaders.Add(TestAuthHandler.RoleClaimHeaderName, "Admin");
		Uri pageUri = new(client.BaseAddress!, AdaPage); // CreateClient always sets BaseAddress.
		string html = await client.GetStringAsync(pageUri, timeout.Token);
		await using BlazorCircuitClient circuit = await BlazorCircuitClient.ConnectAsync(factory.Server, headers =>
		{
			headers.Append(TestAuthHandler.UserHeaderName, "an-admin");
			headers.Append(TestAuthHandler.RoleClaimHeaderName, "Admin");
		}, timeout.Token);

		// Act
		await circuit.StartCircuitAsync(client.BaseAddress!, pageUri, timeout.Token);
		await circuit.AddRootComponentsAsync(html, timeout.Token);
		await circuit.WaitForRenderBatchHoldingAsync("ada@example.com", timeout.Token);

		// Assert
		html.Should().Contain("<title>Edit Profile Fields</title>");
		html.Should().NotContain("ada@example.com", "the form isn't prerendered");
		tenant.Calls.Where(call => call.Call == ManagementApiCall.GetProfileFields).Should()
			.Equal(new RecordedCall(ManagementApiCall.GetProfileFields, UserId: "auth0|ada"));
	}

	// Ada is the User whose Profile Fields the page would read, so a refused request has a Tenant it could have read.
	private static InMemoryTenant SeededTenant()
	{
		return new InMemoryTenant()
			.AddUser("auth0|ada", new ProfileFields("Ada Lovelace", "Ada", "Lovelace", null, null, "ada@example.com"))
			.AddRole(new RoleSummary("rol_admin", "Admin"))
			.AddMember("rol_admin", "auth0|ada");
	}
}
