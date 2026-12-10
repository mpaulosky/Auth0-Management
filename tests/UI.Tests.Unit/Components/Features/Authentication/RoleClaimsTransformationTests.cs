// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     RoleClaimsTransformationTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using System.Security.Claims;

using Domain.Constants;

using Microsoft.Extensions.Options;

using UI.Components.Features.Authentication;

namespace UI.Tests.Unit.Components.Features.Authentication;

public class RoleClaimsTransformationTests
{
	private readonly RoleClaimsTransformation _sut = new(Options.Create(new Auth0Options()));

	[Theory]
	[InlineData("Admin")]
	[InlineData("[\"User\",\"Admin\"]")]
	public async Task TransformAsync_RoleClaimHoldsAdmin_AddsAdminRole(string roleClaimValue)
	{
		// Arrange
		ClaimsPrincipal principal =
			CreateAuthenticatedPrincipal(new Claim(Auth0Options.DefaultRoleClaimType, roleClaimValue));

		// Act
		ClaimsPrincipal result = await _sut.TransformAsync(principal);

		// Assert
		result.IsInRole(ApplicationConstants.AdminRole).Should().BeTrue();
	}

	[Fact]
	public async Task TransformAsync_TwoSeparateRoleClaims_AddsAdminRole()
	{
		// Arrange
		ClaimsPrincipal principal = CreateAuthenticatedPrincipal(
			new Claim(Auth0Options.DefaultRoleClaimType, "User"),
			new Claim(Auth0Options.DefaultRoleClaimType, "Admin"));

		// Act
		ClaimsPrincipal result = await _sut.TransformAsync(principal);

		// Assert
		result.IsInRole(ApplicationConstants.AdminRole).Should().BeTrue();
	}

	[Fact]
	public async Task TransformAsync_BracketedValueThatIsNotJson_TakesTheValueAsTheRole()
	{
		// Arrange
		const string roleClaimValue = "[Admin";
		ClaimsPrincipal principal =
			CreateAuthenticatedPrincipal(new Claim(Auth0Options.DefaultRoleClaimType, roleClaimValue));

		// Act
		ClaimsPrincipal result = await _sut.TransformAsync(principal);

		// Assert
		result.FindAll(ClaimTypes.Role).Should().ContainSingle().Which.Value.Should().Be(roleClaimValue);
	}

	[Fact]
	public async Task TransformAsync_NoRoleClaim_GrantsNoAdminRole()
	{
		// Arrange
		ClaimsPrincipal principal = CreateAuthenticatedPrincipal();

		// Act
		ClaimsPrincipal result = await _sut.TransformAsync(principal);

		// Assert
		result.IsInRole(ApplicationConstants.AdminRole).Should().BeFalse();
	}

	[Fact]
	public async Task TransformAsync_OnlyUserRoleClaim_GrantsNoAdminRole()
	{
		// Arrange
		ClaimsPrincipal principal =
			CreateAuthenticatedPrincipal(new Claim(Auth0Options.DefaultRoleClaimType, "User"));

		// Act
		ClaimsPrincipal result = await _sut.TransformAsync(principal);

		// Assert
		result.IsInRole(ApplicationConstants.AdminRole).Should().BeFalse();
	}

	[Fact]
	public async Task TransformAsync_CalledTwice_DoesNotDuplicateRoles()
	{
		// Arrange
		ClaimsPrincipal principal =
			CreateAuthenticatedPrincipal(new Claim(Auth0Options.DefaultRoleClaimType, "Admin"));

		// Act
		ClaimsPrincipal onceTransformed = await _sut.TransformAsync(principal);
		ClaimsPrincipal twiceTransformed = await _sut.TransformAsync(onceTransformed);

		// Assert
		twiceTransformed.FindAll(ClaimTypes.Role).Should().ContainSingle();
	}

	[Fact]
	public async Task TransformAsync_CustomRoleClaimType_IsHonouredAndDefaultTypeClaimsAreIgnored()
	{
		// Arrange
		const string customRoleClaimType = "https://custom/roles";
		RoleClaimsTransformation sut =
			new(Options.Create(new Auth0Options { RoleClaimType = customRoleClaimType }));
		ClaimsPrincipal principal = CreateAuthenticatedPrincipal(
			new Claim(Auth0Options.DefaultRoleClaimType, "User"),
			new Claim(customRoleClaimType, "Admin"));

		// Act
		ClaimsPrincipal result = await sut.TransformAsync(principal);

		// Assert
		result.FindAll(ClaimTypes.Role).Should().ContainSingle().Which.Value.Should().Be("Admin");
	}

	[Fact]
	public async Task TransformAsync_UnauthenticatedPrincipal_GainsNoRoles()
	{
		// Arrange
		ClaimsPrincipal principal = new(new ClaimsIdentity());

		// Act
		ClaimsPrincipal result = await _sut.TransformAsync(principal);

		// Assert
		result.FindAll(ClaimTypes.Role).Should().BeEmpty();
	}

	[Fact]
	public async Task TransformAsync_UnauthenticatedPrincipal_ReturnsSameInstance()
	{
		// Arrange
		ClaimsPrincipal principal =
			new(new ClaimsIdentity([new Claim(Auth0Options.DefaultRoleClaimType, "Admin")]));

		// Act
		ClaimsPrincipal result = await _sut.TransformAsync(principal);

		// Assert
		result.Should().BeSameAs(principal);
	}

	[Theory]
	[InlineData("[\"Admin\",\"Admin\"]")]
	[InlineData("Admin", "Admin")]
	[InlineData("[\"Admin\"]", "Admin")]
	public async Task TransformAsync_DuplicateRoles_AddsEachRoleOnce(params string[] roleClaimValues)
	{
		// Arrange
		ClaimsPrincipal principal = CreateAuthenticatedPrincipal(
			[.. roleClaimValues.Select(value => new Claim(Auth0Options.DefaultRoleClaimType, value))]);

		// Act
		ClaimsPrincipal result = await _sut.TransformAsync(principal);

		// Assert
		result.FindAll(ClaimTypes.Role).Should().ContainSingle().Which.Value.Should().Be("Admin");
	}

	[Theory]
	[InlineData("", "Admin")]
	[InlineData("   ", "Admin")]
	[InlineData("[\"\",\"Admin\"]")]
	[InlineData("[null,\"Admin\"]")]
	public async Task TransformAsync_EmptyRoleValues_DropsThem(params string[] roleClaimValues)
	{
		// Arrange
		ClaimsPrincipal principal = CreateAuthenticatedPrincipal(
			[.. roleClaimValues.Select(value => new Claim(Auth0Options.DefaultRoleClaimType, value))]);

		// Act
		ClaimsPrincipal result = await _sut.TransformAsync(principal);

		// Assert
		result.FindAll(ClaimTypes.Role).Select(claim => claim.Value).Should().Equal("Admin");
	}

	[Theory]
	[InlineData("[\" \"]")]
	[InlineData("[\"Admin\",\" \"]", "Admin")]
	public async Task TransformAsync_WhitespaceOnlyJsonArrayEntry_DropsIt(string roleClaimValue, params string[] expected)
	{
		// Arrange
		ClaimsPrincipal principal =
			CreateAuthenticatedPrincipal(new Claim(Auth0Options.DefaultRoleClaimType, roleClaimValue));

		// Act
		ClaimsPrincipal result = await _sut.TransformAsync(principal);

		// Assert
		result.FindAll(ClaimTypes.Role).Select(claim => claim.Value).Should().Equal(expected);
	}

	[Fact]
	public async Task TransformAsync_JsonArrayEntryWithSurroundingWhitespace_KeepsItUntrimmed()
	{
		// Arrange
		ClaimsPrincipal principal =
			CreateAuthenticatedPrincipal(new Claim(Auth0Options.DefaultRoleClaimType, "[\" Admin \"]"));

		// Act
		ClaimsPrincipal result = await _sut.TransformAsync(principal);

		// Assert
		result.FindAll(ClaimTypes.Role).Select(claim => claim.Value).Should().Equal(" Admin ");
	}

	[Fact]
	public async Task TransformAsync_RoleAlreadyPresent_DoesNotAddItAgain()
	{
		// Arrange
		ClaimsPrincipal principal = CreateAuthenticatedPrincipal(
			new Claim(ClaimTypes.Role, "Admin"),
			new Claim(Auth0Options.DefaultRoleClaimType, "Admin"));

		// Act
		ClaimsPrincipal result = await _sut.TransformAsync(principal);

		// Assert
		result.FindAll(ClaimTypes.Role).Should().ContainSingle().Which.Value.Should().Be("Admin");
	}

	[Fact]
	public async Task TransformAsync_RolesAdded_LeavesInputPrincipalUnchanged()
	{
		// Arrange
		ClaimsPrincipal principal = new(
		[
			new ClaimsIdentity([new Claim(Auth0Options.DefaultRoleClaimType, "Admin")], "Test"),
			new ClaimsIdentity([new Claim("second", "value")], "Second"),
		]);
		Claim[][] claimsBefore = [.. principal.Identities.Select(identity => identity.Claims.ToArray())];

		// Act
		ClaimsPrincipal result = await _sut.TransformAsync(principal);

		// Assert
		result.IsInRole(ApplicationConstants.AdminRole).Should().BeTrue();
		principal.FindAll(ClaimTypes.Role).Should().BeEmpty();
		principal.IsInRole(ApplicationConstants.AdminRole).Should().BeFalse();
		principal.Identities.Select(identity => identity.Claims.ToArray())
			.Should().BeEquivalentTo(claimsBefore, options => options.WithStrictOrdering().ComparingByMembers<Claim>());
	}

	[Fact]
	public async Task TransformAsync_RolesAdded_ReturnsNewPrincipalWithClonedIdentitiesInOrder()
	{
		// Arrange
		ClaimsIdentity first = new([new Claim(Auth0Options.DefaultRoleClaimType, "[\"User\",\"Admin\"]")], "Test");
		ClaimsIdentity second = new([new Claim("second", "value")], "Second");
		ClaimsIdentity third = new([new Claim("third", "value")], "Third");
		ClaimsPrincipal principal = new([first, second, third]);

		// Act
		ClaimsPrincipal result = await _sut.TransformAsync(principal);

		// Assert
		result.Should().NotBeSameAs(principal);
		ClaimsIdentity[] identities = [.. result.Identities];
		identities.Should().HaveCount(3);
		identities.Should().AllSatisfy(identity =>
			principal.Identities.Should().NotContain(input => ReferenceEquals(input, identity)));
		identities.Select(identity => identity.AuthenticationType).Should().Equal("Test", "Second", "Third");
		identities[0].FindAll(ClaimTypes.Role).Select(claim => claim.Value).Should().Equal("User", "Admin");
		identities[1].FindAll(ClaimTypes.Role).Should().BeEmpty();
		identities[2].FindAll(ClaimTypes.Role).Should().BeEmpty();
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task TransformAsync_NoMissingRoles_ReturnsSameInstance(bool rolesAlreadyMapped)
	{
		// Arrange
		ClaimsPrincipal principal = rolesAlreadyMapped
			? CreateAuthenticatedPrincipal(
				new Claim(Auth0Options.DefaultRoleClaimType, "[\"User\",\"Admin\"]"),
				new Claim(ClaimTypes.Role, "User"),
				new Claim(ClaimTypes.Role, "Admin"))
			: CreateAuthenticatedPrincipal(new Claim("other", "value"));

		// Act
		ClaimsPrincipal result = await _sut.TransformAsync(principal);

		// Assert
		result.Should().BeSameAs(principal);
	}

	private static ClaimsPrincipal CreateAuthenticatedPrincipal(params Claim[] claims) =>
		new(new ClaimsIdentity(claims, "Test"));
}
