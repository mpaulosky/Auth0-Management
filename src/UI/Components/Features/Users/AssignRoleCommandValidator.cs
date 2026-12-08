// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AssignRoleCommandValidator.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

using FluentValidation;

namespace UI.Components.Features.Users;

/// <summary>
///   Validates that a <see cref="AssignRoleCommand" /> names the User and the Role, to assign a Role to a User.
/// </summary>
public sealed class AssignRoleCommandValidator : AbstractValidator<AssignRoleCommand>
{
	/// <summary>
	///   Initializes a new instance of <see cref="AssignRoleCommandValidator" />.
	/// </summary>
	public AssignRoleCommandValidator()
	{
		RuleFor(command => command.UserId)
			.Must(id => !string.IsNullOrWhiteSpace(id))
			.WithErrorCode(RoleChangeErrors.UserIdRequired)
			.WithMessage(RoleChangeErrors.UserIdRequiredMessage);

		RuleFor(command => command.RoleId)
			.Must(id => !string.IsNullOrWhiteSpace(id))
			.WithErrorCode(RoleChangeErrors.RoleIdRequired)
			.WithMessage(RoleChangeErrors.RoleIdRequiredMessage);
	}
}
