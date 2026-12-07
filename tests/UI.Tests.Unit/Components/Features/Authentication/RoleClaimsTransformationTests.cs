// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     RoleClaimsTransformationTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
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
	public async Task TransformAsync_RolesAdded_ReturnsNewPrincipalAndLeavesInputUnchanged()
	{
		// Arrange
		ClaimsPrincipal principal =
			CreateAuthenticatedPrincipal(new Claim(Auth0Options.DefaultRoleClaimType, "Admin"));
		(string Type, string Value)[] claimsBefore = [.. principal.Claims.Select(claim => (claim.Type, claim.Value))];

		// Act
		ClaimsPrincipal result = await _sut.TransformAsync(principal);

		// Assert
		result.Should().NotBeSameAs(principal);
		result.IsInRole(ApplicationConstants.AdminRole).Should().BeTrue();
		principal.FindAll(ClaimTypes.Role).Should().BeEmpty();
		principal.Claims.Select(claim => (claim.Type, claim.Value)).Should().Equal(claimsBefore);
	}

	private static ClaimsPrincipal CreateAuthenticatedPrincipal(params Claim[] claims) =>
		new(new ClaimsIdentity(claims, "Test"));
}
