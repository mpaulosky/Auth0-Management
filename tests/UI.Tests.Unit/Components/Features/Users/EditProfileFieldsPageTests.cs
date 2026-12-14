// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     EditProfileFieldsPageTests.cs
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
///   The Edit Profile Fields page, as a signed-in Admin, with the real handlers and validator over an in-memory
///   Tenant, or a substitute Management API where the Tenant can't stand in.
/// </summary>
public partial class EditProfileFieldsPageTests : BunitContext
{
	private const string AdaId = "auth0|ada";
	private const string AdaPage = "admin/users/profile-fields?user=auth0%7Cada";
	private const string BoundaryText = "auth0-own-error-text-1f9c";

	private static readonly UserSummary s_admin = new("auth0|admin", "Grace Admin", "admin@example.com");
	private static readonly RoleSummary s_adminRole = new("rol_admin", ApplicationConstants.AdminRole);

	// Ada's Profile Fields in the Tenant: she has no nickname.
	private static readonly ProfileFields s_ada = new("Ada Lovelace", "Ada", "Lovelace", null,
		"https://example.com/ada.png", "ada@example.com");

	// The signed-in Admin holds the Admin Role through the Tenant's memberships, which the handler confirms.
	private readonly InMemoryTenant _tenant = new InMemoryTenant()
		.AddUser(s_admin)
		.AddUser(AdaId, s_ada)
		.AddRole(s_adminRole)
		.AddMember(s_adminRole.Id, s_admin.Id);

	// The page's Management API: the Tenant, unless a test points it at its own stub before it renders.
	private IManagementApi _managementApi;

	public EditProfileFieldsPageTests()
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

	/// <summary>Why a save fails in a test.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum SaveFailure
	{
		FieldNotEditable,
		InvalidEmail,
		NothingChanged,
		AdminRoleRemoved,
		RateLimited,
		UnknownCode,
	}

	/// <summary>Why the User's Profile Fields can't be loaded in a test.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum LoadFailure
	{
		UserNotFound,
		Unavailable,
		UnknownCode,
		NoUserInTheQuery,
	}

	public static TheoryData<SaveFailure> SaveFailures =>
	[
		SaveFailure.FieldNotEditable, SaveFailure.InvalidEmail, SaveFailure.NothingChanged,
		SaveFailure.AdminRoleRemoved, SaveFailure.RateLimited, SaveFailure.UnknownCode,
	];

	public static TheoryData<LoadFailure> LoadFailures =>
		[LoadFailure.UserNotFound, LoadFailure.Unavailable, LoadFailure.UnknownCode, LoadFailure.NoUserInTheQuery];

	[Fact]
	public void Render_UserLoaded_ShowsTheSixFieldsFilledAndNoOtherInput()
	{
		// Arrange
		// The Tenant holds Ada, who has every Profile Field but a nickname.

		// Act
		IRenderedComponent<EditProfileFieldsPage> cut = RenderLoaded();

		// Assert
		cut.FindAll("form").Should().ContainSingle();
		cut.FindAll("label").Select(label => label.TextContent.Trim()).Should()
			.Equal("Name", "Given name", "Family name", "Nickname", "Picture URL", "Email");
		ValueOf(cut, "Name").Should().Be("Ada Lovelace");
		ValueOf(cut, "Given name").Should().Be("Ada");
		ValueOf(cut, "Family name").Should().Be("Lovelace");
		ValueOf(cut, "Nickname").Should().BeEmpty();
		ValueOf(cut, "Picture URL").Should().Be("https://example.com/ada.png");
		ValueOf(cut, "Email").Should().Be("ada@example.com");
		IReadOnlyList<IElement> controls = cut.FindAll("input, select, textarea");
		controls.Should().HaveCount(6);
		controls.Should().OnlyContain(control => control.LocalName == "input" && control.GetAttribute("type") == "text");
		cut.FindAll("[role='alert']").Should().BeEmpty();
	}

	[Fact]
	public async Task Submit_OneFieldChanged_SavesOnlyThatFieldAndSaysSo()
	{
		// Arrange
		IRenderedComponent<EditProfileFieldsPage> cut = RenderLoaded();

		// Act
		await TypeAsync(cut, "Given name", "Augusta");
		await SaveAsync(cut);

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("[role='status']").Should().ContainSingle());
		cut.Find("[role='status']").TextContent.Trim().Should().Be("The Profile Fields were saved.");
		RecordedCall update = _tenant.Calls.Should()
			.ContainSingle(call => call.Call == ManagementApiCall.UpdateProfileFields).Subject;
		update.UserId.Should().Be(AdaId);
		update.Fields.Should().Be(new ProfileFields(null, "Augusta", null, null, null, null));
		ValueOf(cut, "Given name").Should().Be("Augusta");
		cut.FindAll("[role='alert']").Should().BeEmpty();
	}

	[Fact]
	public async Task Submit_SavedFieldSavedAgainUnchanged_HasNothingToChange()
	{
		// Arrange
		IRenderedComponent<EditProfileFieldsPage> cut = RenderLoaded();
		await TypeAsync(cut, "Given name", "Augusta");
		await SaveAsync(cut);
		cut.WaitForAssertion(() => cut.FindAll("[role='status']").Should().ContainSingle());

		// Act
		await SaveAsync(cut);

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("[role='alert']").Should().ContainSingle());
		Alert(cut).Should().Be("Change at least one Profile Field before saving. (Profile.NothingToChange)");
		cut.FindAll("[role='status']").Should().BeEmpty();
		_tenant.Calls.Should().ContainSingle(call => call.Call == ManagementApiCall.UpdateProfileFields);
	}

	[Theory]
	[MemberData(nameof(SaveFailures))]
	public async Task Submit_SaveFails_ShowsTheCodesFixedMessageAndCode(SaveFailure failure)
	{
		// Arrange
		string label = failure == SaveFailure.InvalidEmail ? "Email" : "Name";
		string? typed = failure switch
		{
			SaveFailure.InvalidEmail => "ada.example.com",
			SaveFailure.NothingChanged => null,
			_ => "Augusta Ada King",
		};
		string expected;
		switch (failure)
		{
			case SaveFailure.FieldNotEditable:
				_managementApi = StubbedTenant();
				_managementApi.UpdateProfileFieldsAsync(AdaId, Arg.Any<ProfileFields>(), Arg.Any<CancellationToken>())
					.Returns(Result.Fail("User.FieldNotEditable", BoundaryText));
				expected = "Auth0 won't change this User's profile, because their social or enterprise connection updates " +
					"it at each sign-in. (User.FieldNotEditable)";
				break;
			case SaveFailure.InvalidEmail:
				expected = "Enter an email address, such as ada@example.com. (Profile.EmailInvalid)";
				break;
			case SaveFailure.NothingChanged:
				expected = "Change at least one Profile Field before saving. (Profile.NothingToChange)";
				break;
			case SaveFailure.AdminRoleRemoved:
				_tenant.RemoveMember(s_adminRole.Id, s_admin.Id);
				expected = "Only an Admin can change a User's Profile Fields. (Admin.Required)";
				break;
			case SaveFailure.RateLimited:
				_tenant.Fail(ManagementApiCall.UpdateProfileFields, "ManagementApi.RateLimited");
				expected = "Auth0 is receiving too many requests. Wait a moment and try again. (ManagementApi.RateLimited)";
				break;
			case SaveFailure.UnknownCode:
				_managementApi = StubbedTenant();
				_managementApi.UpdateProfileFieldsAsync(AdaId, Arg.Any<ProfileFields>(), Arg.Any<CancellationToken>())
					.Returns(Result.Fail("Auth0.Unexpected", BoundaryText));
				expected = "The Profile Fields couldn't be saved. Try again later. (Auth0.Unexpected)";
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(failure), failure, null);
		}

		IRenderedComponent<EditProfileFieldsPage> cut = RenderLoaded();

		// Act
		if (typed is not null)
		{
			await TypeAsync(cut, label, typed);
		}

		await SaveAsync(cut);

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("[role='alert']").Should().ContainSingle());
		Alert(cut).Should().Be(expected);
		cut.FindAll("[role='status']").Should().BeEmpty();
		cut.Markup.Should().NotContain(BoundaryText);
		ValueOf(cut, label).Should().Be(typed ?? "Ada Lovelace");
		ValueOf(cut, "Family name").Should().Be("Lovelace");
		_tenant.ProfileFieldsOf(AdaId).Should().Be(s_ada);
	}

	[Theory]
	[MemberData(nameof(LoadFailures))]
	public void Render_LoadFails_ShowsTheCodesFixedMessageInsteadOfTheForm(LoadFailure failure)
	{
		// Arrange
		string page = AdaPage;
		string expected;
		switch (failure)
		{
			case LoadFailure.UserNotFound:
				page = "admin/users/profile-fields?user=auth0%7Cmissing";
				expected = "The User wasn't found. They may have been deleted in Auth0. (User.NotFound)";
				break;
			case LoadFailure.Unavailable:
				_tenant.Fail(ManagementApiCall.GetProfileFields, "ManagementApi.Unavailable");
				expected = "Auth0 couldn't be reached. Try again later. (ManagementApi.Unavailable)";
				break;
			case LoadFailure.UnknownCode:
				_managementApi = Substitute.For<IManagementApi>();
				_managementApi.GetProfileFieldsAsync(AdaId, Arg.Any<CancellationToken>())
					.Returns(Result.Fail<ProfileFields>("Auth0.Unexpected", BoundaryText));
				expected = "The User's Profile Fields couldn't be loaded. Try again later. (Auth0.Unexpected)";
				break;
			case LoadFailure.NoUserInTheQuery:
				page = "admin/users/profile-fields";
				expected = "Choose a User from the Users page. (Profile.UserIdRequired)";
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(failure), failure, null);
		}

		Services.GetRequiredService<NavigationManager>().NavigateTo(page);

		// Act
		IRenderedComponent<EditProfileFieldsPage> cut = Render<EditProfileFieldsPage>();

		// Assert
		cut.WaitForAssertion(() => cut.FindAll("[role='alert']").Should().ContainSingle());
		Alert(cut).Should().Be(expected);
		cut.FindAll("form").Should().BeEmpty();
		cut.FindAll("input, select, textarea, button").Should().BeEmpty();
		cut.Markup.Should().NotContain(BoundaryText);
		if (failure == LoadFailure.NoUserInTheQuery)
		{
			_tenant.Calls.Should().BeEmpty();
		}
	}

	// Opens the page for Ada and waits for her Profile Fields.
	private IRenderedComponent<EditProfileFieldsPage> RenderLoaded()
	{
		Services.GetRequiredService<NavigationManager>().NavigateTo(AdaPage);
		IRenderedComponent<EditProfileFieldsPage> cut = Render<EditProfileFieldsPage>();
		cut.WaitForAssertion(() => cut.FindAll("form").Should().ContainSingle());

		return cut;
	}

	// The input a label names, found the way a person finds it: by the label's text.
	private static IElement InputFor(IRenderedComponent<EditProfileFieldsPage> cut, string label)
	{
		IElement named = cut.FindAll("label").Should().ContainSingle(element => element.TextContent.Trim() == label)
			.Subject;
		string? id = named.GetAttribute("for");
		id.Should().NotBeNullOrWhiteSpace();

		return cut.FindAll("input").Should().ContainSingle(input => input.Id == id).Subject;
	}

	private static string ValueOf(IRenderedComponent<EditProfileFieldsPage> cut, string label)
	{
		return InputFor(cut, label).GetAttribute("value") ?? string.Empty;
	}

	private static Task TypeAsync(IRenderedComponent<EditProfileFieldsPage> cut, string label, string value)
	{
		return InputFor(cut, label).ChangeAsync(new ChangeEventArgs { Value = value });
	}

	// Submits the form with its one submit button, "Save".
	private static async Task SaveAsync(IRenderedComponent<EditProfileFieldsPage> cut)
	{
		IElement button = cut.FindAll("form button[type='submit']").Should().ContainSingle().Subject;
		button.TextContent.Trim().Should().Be("Save");
		await button.ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
	}

	// The page's one alert, trimmed, with each run of whitespace as one space.
	private static string Alert(IRenderedComponent<EditProfileFieldsPage> cut)
	{
		IElement alert = cut.FindAll("[role='alert']").Should().ContainSingle().Subject;

		return Whitespace().Replace(alert.TextContent, " ").Trim();
	}

	// The Tenant's answers from a stub, for the failures the in-memory Tenant can't give: Ada's Profile Fields, and the
	// signed-in Admin's Admin Role.
	private static IManagementApi StubbedTenant()
	{
		IManagementApi managementApi = Substitute.For<IManagementApi>();
		managementApi.GetProfileFieldsAsync(AdaId, Arg.Any<CancellationToken>()).Returns(Result.Ok(s_ada));
		managementApi.ListUserRolesAsync(s_admin.Id, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>([s_adminRole]));

		return managementApi;
	}

	[GeneratedRegex(@"\s+")]
	private static partial Regex Whitespace();
}
