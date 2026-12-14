// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersPageCreateRoleTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using System.Text.RegularExpressions;

using AngleSharp.Dom;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

using UI.Components.Features.Users;
using UI.InMemory;

namespace UI.Tests.Unit.Components.Features.Users;

/// <summary>
///   Creating a Role from the Users page, as a signed-in Admin, with the real handlers and validators over an in-memory
///   Tenant, or a substitute Management API where the Tenant can't stand in.
/// </summary>
public partial class UsersPageCreateRoleTests : BunitContext
{
	private const string BoundaryText = "auth0-own-error-text-41f7";

	private static readonly UserSummary s_admin = new("auth0|admin", "Ada Admin", "ada@example.com");
	private static readonly UserSummary s_grace = new("auth0|grace", "Grace Hopper", "grace@example.com");

	private static readonly RoleSummary s_adminRole = new("rol_admin", ApplicationConstants.AdminRole);
	private static readonly RoleSummary s_auditor = new("rol_auditor", "Auditor");
	private static readonly RoleSummary s_editor = new("rol_editor", "Editor");
	private static readonly RoleSummary s_viewer = new("rol_viewer", "Viewer");

	// The first User's Role buttons before any Role is created: Ada Admin holds Admin and Editor.
	private static readonly string[] OriginalButtons =
	[
		"Remove Admin from Ada Admin", "Assign Auditor to Ada Admin", "Remove Editor from Ada Admin",
		"Assign Viewer to Ada Admin",
	];

	// The signed-in Admin holds the Admin Role through the Tenant's memberships, which the handler confirms.
	private readonly InMemoryTenant _tenant = new InMemoryTenant()
		.AddUser(s_admin).AddUser(s_grace)
		.AddRole(s_viewer).AddRole(s_adminRole).AddRole(s_editor).AddRole(s_auditor)
		.AddMember(s_adminRole.Id, s_admin.Id)
		.AddMember(s_adminRole.Id, s_grace.Id)
		.AddMember(s_editor.Id, s_admin.Id);

	// The page's Management API: the Tenant, unless a test points it at its own stub before it renders.
	private IManagementApi _managementApi;

	public UsersPageCreateRoleTests()
	{
		_managementApi = _tenant;
		Services.AddSingleton<IManagementApi>(_ => _managementApi);
		Services.AddUsersPage();
		AddAuthorization()
			.SetAuthorized(s_admin.Name!)
			.SetRoles(ApplicationConstants.AdminRole)
			.SetClaims(new Claim(ClaimTypes.NameIdentifier, s_admin.Id));

		// The renderer comes last: bUnit takes no more services once it's resolved.
		SetRendererInfo(new RendererInfo("Server", isInteractive: true));
	}

	/// <summary>Why a Role's creation fails in a test.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum CreateFailure
	{
		BlankName,
		ExistingName,
		RateLimited,
		Forbidden,
		Unavailable,
		AdminRoleRemoved,
		NameTooLong,
		DescriptionTooLong,
	}

	public static TheoryData<CreateFailure> CreateFailures =>
	[
		CreateFailure.BlankName, CreateFailure.ExistingName, CreateFailure.RateLimited, CreateFailure.Forbidden,
		CreateFailure.Unavailable, CreateFailure.AdminRoleRemoved, CreateFailure.NameTooLong,
		CreateFailure.DescriptionTooLong,
	];

	[Fact]
	public async Task SubmitCreateRole_CreateSucceeds_ReloadsListWithTheNewRolesAssignButton()
	{
		// Arrange
		IRenderedComponent<UsersPage> cut = RenderLoaded();

		// Act
		await SubmitAsync(cut, "Support", "Front-line staff");

		// Assert
		cut.WaitForAssertion(() => ButtonLabels(cut).Should().Equal(
			"Remove Admin from Ada Admin", "Assign Auditor to Ada Admin", "Remove Editor from Ada Admin",
			"Assign Support to Ada Admin", "Assign Viewer to Ada Admin"));
		ValueOf(cut, "#new-role-name").Should().BeEmpty();
		ValueOf(cut, "#new-role-description").Should().BeEmpty();
		cut.FindAll("[role='alert']").Should().BeEmpty();
	}

	[Theory]
	[MemberData(nameof(CreateFailures))]
	public async Task SubmitCreateRole_CreateFails_ShowsTheCodesFixedMessageInTheForm(CreateFailure failure)
	{
		// Arrange
		IRenderedComponent<UsersPage> cut = RenderLoaded();
		string name = failure switch
		{
			CreateFailure.BlankName => "   ",
			CreateFailure.ExistingName => "Viewer",
			CreateFailure.NameTooLong => new string('a', 51),
			_ => "Support",
		};
		string description = failure == CreateFailure.DescriptionTooLong ? new string('d', 141) : "Front-line staff";
		string expected;
		switch (failure)
		{
			case CreateFailure.BlankName:
				expected = "Enter a name for the Role. (Role.NameRequired)";
				break;
			case CreateFailure.ExistingName:
				expected = "A Role with that name already exists. (Role.AlreadyExists)";
				break;
			case CreateFailure.RateLimited:
				_tenant.Fail(ManagementApiCall.CreateRole, "ManagementApi.RateLimited");
				expected = "Auth0 is receiving too many requests. Wait a moment and try again. (ManagementApi.RateLimited)";
				break;
			case CreateFailure.Forbidden:
				_tenant.Fail(ManagementApiCall.CreateRole, "ManagementApi.Forbidden");
				expected = "The app isn't allowed to do that in Auth0. Check the Machine to Machine application's scopes. " +
					"(ManagementApi.Forbidden)";
				break;
			case CreateFailure.Unavailable:
				_tenant.Fail(ManagementApiCall.CreateRole, "ManagementApi.Unavailable");
				expected = "Auth0 couldn't be reached. Try again later. (ManagementApi.Unavailable)";
				break;
			case CreateFailure.AdminRoleRemoved:
				_tenant.RemoveMember(s_adminRole.Id, s_admin.Id);
				expected = "Only an Admin can change Roles. (Admin.Required)";
				break;
			case CreateFailure.NameTooLong:
				expected = "Enter a Role name of at most 50 characters. (Role.NameTooLong)";
				break;
			case CreateFailure.DescriptionTooLong:
				expected = "Enter a description of at most 140 characters. (Role.DescriptionTooLong)";
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(failure), failure, null);
		}

		// Act
		await SubmitAsync(cut, name, description);

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("form [role='alert']").Should().ContainSingle());
		FormAlert(cut).Should().Be(expected);
		cut.FindAll("[role='alert']").Should().ContainSingle();
		ButtonLabels(cut).Should().Equal(OriginalButtons);
		ValueOf(cut, "#new-role-name").Should().Be(name);
		_tenant.Roles.Should().Equal(s_viewer, s_adminRole, s_editor, s_auditor);
	}

	[Fact]
	public async Task SubmitCreateRole_CodeWithoutMessage_ShowsGenericMessageNotTheFailuresText()
	{
		// Arrange
		_managementApi = StubbedTenant();
		_managementApi.CreateRoleAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
			.Returns(Result.Fail<RoleSummary>("Auth0.Unexpected", BoundaryText));
		IRenderedComponent<UsersPage> cut = RenderLoaded();

		// Act
		await SubmitAsync(cut, "Support", "Front-line staff");

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("form [role='alert']").Should().ContainSingle());
		FormAlert(cut).Should().Be("The Role couldn't be created. Try again later. (Auth0.Unexpected)");
		cut.Markup.Should().NotContain(BoundaryText);
	}

	[Fact]
	public async Task SubmitCreateRole_ReloadFails_KeepsListAndSaysTheRoleWasCreated()
	{
		// Arrange
		IRenderedComponent<UsersPage> cut = RenderLoaded();
		_tenant.FailOnce(ManagementApiCall.ListUsers, ManagementApiErrors.Unavailable);

		// Act
		await SubmitAsync(cut, "Support", "Front-line staff");

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("form [role='alert']").Should().ContainSingle());
		FormAlert(cut).Should()
			.Be("The Role was created, but the list couldn't be refreshed. Reload the page later to see it.");
		cut.FindAll("[role='alert']").Should().ContainSingle();
		ButtonLabels(cut).Should().Equal(OriginalButtons);
		_tenant.Roles.Should().ContainSingle(role => role.Name == "Support");
	}

	private IRenderedComponent<UsersPage> RenderLoaded()
	{
		IRenderedComponent<UsersPage> cut = Render<UsersPage>();
		cut.WaitForAssertion(() => cut.FindAll("tbody tr").Should().HaveCount(2));

		return cut;
	}

	// Types the name and the description, then submits the form with its "Create Role" button.
	private static async Task SubmitAsync(IRenderedComponent<UsersPage> cut, string name, string description)
	{
		await cut.Find("#new-role-name").ChangeAsync(new ChangeEventArgs { Value = name });
		await cut.Find("#new-role-description").ChangeAsync(new ChangeEventArgs { Value = description });
		IElement button = cut.FindAll("form button[type='submit']").Should()
			.ContainSingle(submit => submit.TextContent.Trim() == "Create Role").Subject;
		await button.ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
	}

	// The first User's Role buttons, by their accessible names.
	private static string?[] ButtonLabels(IRenderedComponent<UsersPage> cut)
	{
		return [.. cut.FindAll("tbody tr")[0].QuerySelectorAll("button")
			.Select(button => button.GetAttribute("aria-label"))];
	}

	private static string ValueOf(IRenderedComponent<UsersPage> cut, string selector)
	{
		return cut.Find(selector).GetAttribute("value") ?? string.Empty;
	}

	// The create-Role form's one alert, trimmed, with each run of whitespace as one space.
	private static string FormAlert(IRenderedComponent<UsersPage> cut)
	{
		IElement alert = cut.FindAll("form [role='alert']").Should().ContainSingle().Subject;

		return Whitespace().Replace(alert.TextContent, " ").Trim();
	}

	// The Tenant's answers from a stub, for the failure the in-memory Tenant can't give: the same Users, Roles and
	// memberships as _tenant.
	private static IManagementApi StubbedTenant()
	{
		IManagementApi managementApi = Substitute.For<IManagementApi>();
		managementApi.ListUsersAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>([s_admin, s_grace]));
		managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([s_viewer, s_adminRole, s_editor, s_auditor]));
		managementApi.ListRoleMembersAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>([]));
		managementApi.ListRoleMembersAsync(s_adminRole.Id, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>([s_admin, s_grace]));
		managementApi.ListRoleMembersAsync(s_editor.Id, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>([s_admin]));
		managementApi.ListUserRolesAsync(s_admin.Id, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([s_adminRole, s_editor]));

		return managementApi;
	}

	[GeneratedRegex(@"\s+")]
	private static partial Regex Whitespace();
}
