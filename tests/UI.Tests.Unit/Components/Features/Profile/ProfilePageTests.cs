// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ProfilePageTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;

using AngleSharp.Dom;

using Bunit.TestDoubles;

using UI.Components.Features.Profile;

namespace UI.Tests.Unit.Components.Features.Profile;

public class ProfilePageTests : BunitContext
{
	[Fact]
	public void Render_User_ShowsUserEyebrowProfileTitleAndSpecLead()
	{
		// Arrange
		AddAuthorization().SetAuthorized("a-user");

		// Act
		IRenderedComponent<ProfilePage> cut = Render<ProfilePage>();

		// Assert
		cut.Find("header span").TextContent.Trim().Should().Be("User");
		cut.Find("header h1").TextContent.Trim().Should().Be("Profile");
		cut.Find("header p").TextContent.Trim().Should().Be("The claims Auth0 sent for your sign-in.");
	}

	[Fact]
	public void Render_User_TableHeaderHasAccentBackgroundAndText()
	{
		// Arrange
		AddAuthorization().SetAuthorized("a-user");

		// Act
		IRenderedComponent<ProfilePage> cut = Render<ProfilePage>();

		// Assert
		cut.Find("thead").ClassList.Should().Contain([
			"bg-accent-200",
			"text-accent-800",
			"dark:bg-accent-800",
			"dark:text-accent-200",
		]);
	}

	[Fact]
	public void Render_User_ShowsOneTableRowPerClaim()
	{
		// Arrange
		BunitAuthorizationContext authorization = AddAuthorization().SetAuthorized("a-user");
		Claim[] suppliedClaims = [new(ClaimTypes.Email, "a-user@example.com"), new(ClaimTypes.Role, "Admin")];
		authorization.SetClaims(suppliedClaims);
		Claim[] expectedClaims = [new(ClaimTypes.Name, "a-user"), .. suppliedClaims];

		// Act
		IRenderedComponent<ProfilePage> cut = Render<ProfilePage>();

		// Assert
		IElement[] rows = [.. cut.FindAll("tbody tr")];
		rows.Should().HaveCount(expectedClaims.Length);
		for (int i = 0; i < expectedClaims.Length; i++)
		{
			IElement[] cells = [.. rows[i].QuerySelectorAll("td")];
			cells[0].TextContent.Should().Be(expectedClaims[i].Type);
			cells[1].TextContent.Should().Be(expectedClaims[i].Value);
		}
	}

	[Fact]
	public void Render_User_ClaimTypeCellHasFontMonoTextXsBreakAllClasses()
	{
		// Arrange
		AddAuthorization().SetAuthorized("a-user").SetClaims(new Claim(ClaimTypes.Email, "a-user@example.com"));

		// Act
		IRenderedComponent<ProfilePage> cut = Render<ProfilePage>();

		// Assert
		IElement typeCell = cut.Find("tbody tr td:first-child");
		typeCell.ClassList.Should().Contain(["font-mono", "text-xs", "break-all"]);
	}

	[Fact]
	public void Render_User_ClaimValueCellHasWrapAnywhereClass()
	{
		// Arrange
		AddAuthorization().SetAuthorized("a-user").SetClaims(new Claim(ClaimTypes.Email, "a-user@example.com"));

		// Act
		IRenderedComponent<ProfilePage> cut = Render<ProfilePage>();

		// Assert
		IElement valueCell = cut.Find("tbody tr td:nth-child(2)");
		valueCell.ClassList.Should().Contain("wrap-anywhere");
	}

	[Theory]
	[MemberData(nameof(ClaimShapes))]
	public void Render_UserWithEveryClaim_ShowsNameEmailUserIdAndPictureAboveClaims(ClaimShape shape)
	{
		// Arrange
		AddAuthorization().SetAuthorized("a-user").SetClaims(EveryClaim(shape));

		// Act
		IRenderedComponent<ProfilePage> cut = Render<ProfilePage>();

		// Assert
		cut.Find("[data-summary='name']").TextContent.Trim().Should().Be("Ada Lovelace");
		cut.Find("[data-summary='email']").TextContent.Trim().Should().Be("ada@example.com");
		cut.Find("[data-summary='user-id']").TextContent.Trim().Should().Be("auth0|ada");
		cut.Find("[data-summary='roles']").TextContent.Trim().Should().Be("Admin");
		IElement picture = cut.Find("[data-summary='picture']");
		picture.TextContent.Trim().Should().BeEmpty();
		IElement image = picture.QuerySelectorAll("img").Should().ContainSingle().Subject;
		image.GetAttribute("src").Should().Be("https://cdn.example.com/ada.png");
		image.GetAttribute("alt").Should().Be("Profile picture");
		IElement table = cut.Find("table");
		foreach (IElement place in cut.FindAll("[data-summary]"))
		{
			place.CompareDocumentPosition(table).Should().Be(DocumentPositions.Following);
		}
	}

	[Theory]
	[MemberData(nameof(MissingClaims))]
	public void Render_UserMissingOneSummaryClaim_ShowsFallbackInItsPlaceOnly(Missing missing)
	{
		// Arrange
		Claim[] claims = missing switch
		{
			Missing.Name => [.. EveryClaim().Where(claim => claim.Type != "name")],
			Missing.BlankName => [.. EveryClaim().Where(claim => claim.Type != "name"), new Claim("name", "   ")],
			Missing.Email => [.. EveryClaim().Where(claim => claim.Type != ClaimTypes.Email)],
			Missing.Picture => [.. EveryClaim().Where(claim => claim.Type != "picture")],
			Missing.Roles => [.. EveryClaim().Where(claim => claim.Type != ClaimTypes.Role)],
			_ => throw new ArgumentOutOfRangeException(nameof(missing), missing, "Unknown case."),
		};
		AddAuthorization().SetAuthorized("a-user").SetClaims(claims);

		// Act
		IRenderedComponent<ProfilePage> cut = Render<ProfilePage>();

		// Assert
		cut.Find("[data-summary='name']").TextContent.Trim().Should()
			.Be(missing is Missing.Name or Missing.BlankName ? "No name" : "Ada Lovelace");
		cut.Find("[data-summary='email']").TextContent.Trim().Should()
			.Be(missing is Missing.Email ? "No email" : "ada@example.com");
		cut.Find("[data-summary='user-id']").TextContent.Trim().Should().Be("auth0|ada");
		cut.Find("[data-summary='roles']").TextContent.Trim().Should()
			.Be(missing is Missing.Roles ? "No Roles" : "Admin");
		cut.FindAll("[data-summary='roles'] [data-role]").Should().HaveCount(missing is Missing.Roles ? 0 : 1);
		if (missing is Missing.Picture)
		{
			cut.FindAll("[data-summary] img").Should().BeEmpty();
			cut.FindAll("[data-summary='picture'] [data-summary='picture-placeholder']").Should().ContainSingle();
		}
		else
		{
			cut.Find("[data-summary='picture'] img").GetAttribute("src").Should()
				.Be("https://cdn.example.com/ada.png");
			cut.FindAll("[data-summary='picture-placeholder']").Should().BeEmpty();
		}
	}

	[Theory]
	[InlineData("javascript:alert(1)")]
	[InlineData("http://cdn.example.com/ada.png")]
	[InlineData("/ada.png")]
	[InlineData("data:image/png;base64,AAAA")]
	[InlineData("not a url")]
	public void Render_PictureClaimNotAbsoluteHttpsUrl_ShowsPlaceholderAndNoImage(string picture)
	{
		// Arrange
		Claim[] claims = [.. EveryClaim().Where(claim => claim.Type != "picture"), new Claim("picture", picture)];
		AddAuthorization().SetAuthorized("a-user").SetClaims(claims);

		// Act
		IRenderedComponent<ProfilePage> cut = Render<ProfilePage>();

		// Assert
		cut.FindAll("[data-summary] img").Should().BeEmpty();
		cut.FindAll("[data-summary='picture'] [data-summary='picture-placeholder']").Should().ContainSingle();
	}

	[Theory]
	[MemberData(nameof(Pictures))]
	public void Render_PictureOrPlaceholder_SitsInFixedSizeNonShrinkingBox(Picture picture)
	{
		// Arrange
		Claim[] claims = picture is Picture.Present
			? EveryClaim()
			: [.. EveryClaim().Where(claim => claim.Type != "picture")];
		AddAuthorization().SetAuthorized("a-user").SetClaims(claims);

		// Act
		IRenderedComponent<ProfilePage> cut = Render<ProfilePage>();

		// Assert
		cut.Find("[data-summary='picture']").ClassList.Should().Contain(["size-16", "shrink-0", "overflow-hidden"]);
		if (picture is Picture.Present)
		{
			cut.Find("[data-summary='picture'] img").ClassList.Should().Contain(["size-full", "object-cover"]);
		}
		else
		{
			cut.Find("[data-summary='picture'] [data-summary='picture-placeholder']").ClassList.Should()
				.Contain("size-full");
		}
	}

	[Fact]
	public void Render_UserWithRoleAndDecoyRolesClaims_ShowsOnlyMappedRoles()
	{
		// Arrange
		AddAuthorization().SetAuthorized("a-user").SetClaims(
			new Claim(ClaimTypes.Role, "Admin"),
			new Claim(ClaimTypes.Role, "Viewer"),
			new Claim("https://other-app/roles", "Decoy"),
			new Claim("https://auth0-management-app/roles", """["Admin","Viewer"]"""));

		// Act
		IRenderedComponent<ProfilePage> cut = Render<ProfilePage>();

		// Assert
		IElement[] roles = [.. cut.FindAll("[data-summary='roles'] [data-role]")];
		roles.Select(role => role.TextContent.Trim()).Should().Equal("Admin", "Viewer");
		roles.Select(role => role.GetAttribute("data-role")).Should().Equal("Admin", "Viewer");
	}

	[Fact]
	public void Render_UserWithEveryClaim_HasNoFormOrEditableControl()
	{
		// Arrange
		AddAuthorization().SetAuthorized("a-user").SetClaims(EveryClaim());

		// Act
		IRenderedComponent<ProfilePage> cut = Render<ProfilePage>();

		// Assert
		// The summary is on the page, so an empty list below is about a page that has it.
		cut.FindAll("[data-summary='name']").Should().ContainSingle();
		cut.FindAll("form, button, input, select, textarea").Should().BeEmpty();
	}

	/// <summary>Which claim types carry the email and the user ID in a test.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum ClaimShape
	{
		Mapped,
		RawOidc,
	}

	/// <summary>Which summary claim a test leaves out, or leaves blank.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum Missing
	{
		Name,
		BlankName,
		Email,
		Picture,
		Roles,
	}

	/// <summary>Whether a test gives the User a picture.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum Picture
	{
		Present,
		Missing,
	}

	public static TheoryData<ClaimShape> ClaimShapes => [ClaimShape.Mapped, ClaimShape.RawOidc];

	public static TheoryData<Missing> MissingClaims =>
		[Missing.Name, Missing.BlankName, Missing.Email, Missing.Picture, Missing.Roles];

	public static TheoryData<Picture> Pictures => [Picture.Present, Picture.Missing];

	// Every claim the summary shows, as Auth0's sign-in leaves them (Mapped) or as the ID token names them (RawOidc).
	private static Claim[] EveryClaim(ClaimShape shape = ClaimShape.Mapped)
	{
		return
		[
			new Claim(shape is ClaimShape.Mapped ? ClaimTypes.Email : "email", "ada@example.com"),
			new Claim(shape is ClaimShape.Mapped ? ClaimTypes.NameIdentifier : "sub", "auth0|ada"),
			new Claim("name", "Ada Lovelace"),
			new Claim("picture", "https://cdn.example.com/ada.png"),
			new Claim(ClaimTypes.Role, "Admin"),
		];
	}
}
