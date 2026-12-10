// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ChangeRoleCommandTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using System.Security.Claims;

using Domain.Constants;

using UI.Components.Features.Users;

namespace UI.Tests.Unit.Components.Features.Users;

public class ChangeRoleCommandTests
{
	private const string AdaId = "auth0|ada";

	private static readonly ClaimsPrincipal s_ada = new(new ClaimsIdentity(
		[new Claim(ClaimTypes.NameIdentifier, AdaId), new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole)],
		"Test"));

	[Theory]
	[InlineData(RoleChange.Remove, AdaId, ApplicationConstants.AdminRole, true)]
	[InlineData(RoleChange.Assign, AdaId, ApplicationConstants.AdminRole, false)]
	[InlineData(RoleChange.Remove, AdaId, "Editor", false)]
	[InlineData(RoleChange.Remove, "auth0|grace", ApplicationConstants.AdminRole, false)]
	[InlineData(RoleChange.Remove, "AUTH0|ADA", ApplicationConstants.AdminRole, false)]
	[InlineData(RoleChange.Remove, AdaId, "admin", false)]
	public void RemovesOwnAdminRole_Change_IsTrueOnlyForTheAdminsOwnAdminRoleRemoval(RoleChange change, string userId,
		string roleName, bool expected)
	{
		// Arrange
		ChangeRoleCommand command = new(userId, "rol_any", change);

		// Act
		bool removesOwn = command.RemovesOwnAdminRole(roleName, s_ada);

		// Assert
		removesOwn.Should().Be(expected);
	}

	[Fact]
	public void RemovesOwnAdminRole_AdminWithoutUserIdentifier_IsFalse()
	{
		// Arrange
		ClaimsPrincipal noId = new(new ClaimsIdentity(
			[new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole)], "Test"));
		ChangeRoleCommand command = new(AdaId, "rol_admin", RoleChange.Remove);

		// Act
		bool removesOwn = command.RemovesOwnAdminRole(ApplicationConstants.AdminRole, noId);

		// Assert
		removesOwn.Should().BeFalse();
	}
}
