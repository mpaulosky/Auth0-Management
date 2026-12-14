// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersPageProfileLinkTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

using UI.Components.Features.Users;
using UI.InMemory;

namespace UI.Tests.Unit.Components.Features.Users;

/// <summary>
///   The link from each User's name in the Users list to the page that edits their Profile Fields.
/// </summary>
public class UsersPageProfileLinkTests : BunitContext
{
	// Ada has a name and an email, the second User only an email, and the third neither.
	private readonly InMemoryTenant _tenant = new InMemoryTenant()
		.AddUser(new UserSummary("auth0|ada", "Ada Lovelace", "ada@example.com"))
		.AddUser(new UserSummary("google-oauth2|10 5/7", null, "grace@example.com"))
		.AddUser(new UserSummary("auth0|nobody", null, null))
		.AddRole(new RoleSummary("rol_viewer", "Viewer"))
		.AddMember("rol_viewer", "auth0|ada");

	public UsersPageProfileLinkTests()
	{
		Services.AddSingleton<IManagementApi>(_tenant);
		Services.AddUsersPage();

		// The renderer comes last: bUnit takes no more services once it's resolved.
		SetRendererInfo(new RendererInfo("Server", isInteractive: true));
	}

	[Fact]
	public void Render_UsersLoaded_LinksEachUsersNameToEditTheirProfileFields()
	{
		// Arrange
		// The Tenant holds three Users.

		// Act
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("tbody tr").Should().HaveCount(3));
		IElement[] rows = [.. cut.FindAll("tbody tr")];
		AssertNameLink(rows[0], "admin/users/profile-fields?user=auth0%7Cada", "Ada Lovelace",
			"Edit the Profile Fields of Ada Lovelace");
		AssertNameLink(rows[1], "admin/users/profile-fields?user=google-oauth2%7C10%205%2F7", "Not set",
			"Edit the Profile Fields of grace@example.com");
		AssertNameLink(rows[2], "admin/users/profile-fields?user=auth0%7Cnobody", "Not set",
			"Edit the Profile Fields of auth0|nobody");
		cut.FindAll("tbody a").Should().HaveCount(3);
		cut.FindAll("thead th").Select(header => header.TextContent.Trim()).Should()
			.Equal("Name", "Email", "Roles", "Change Roles");
		cut.FindAll("tbody button").Select(button => button.GetAttribute("aria-label")).Should().Equal(
			"Remove Viewer from Ada Lovelace", "Assign Viewer to grace@example.com", "Assign Viewer to auth0|nobody");
		cut.FindAll("[role='alert']").Should().BeEmpty();
	}

	// The Name cell holds one link and nothing else: the link's text is the cell's text.
	private static void AssertNameLink(IElement row, string href, string text, string label)
	{
		IElement nameCell = row.QuerySelectorAll("td")[0];
		IElement link = nameCell.QuerySelectorAll("a").Should().ContainSingle().Subject;
		link.GetAttribute("href").Should().Be(href);
		link.TextContent.Should().Be(text);
		nameCell.TextContent.Trim().Should().Be(text);
		link.GetAttribute("aria-label").Should().Be(label);
	}
}
