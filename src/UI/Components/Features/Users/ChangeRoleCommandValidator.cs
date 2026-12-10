// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ChangeRoleCommandValidator.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using FluentValidation;

namespace UI.Components.Features.Users;

/// <summary>
///   Validates that a <see cref="ChangeRoleCommand" /> names the User and the Role, to assign a Role to a User or to
///   remove it from them.
/// </summary>
public sealed class ChangeRoleCommandValidator : AbstractValidator<ChangeRoleCommand>
{
	/// <summary>
	///   Initializes a new instance of <see cref="ChangeRoleCommandValidator" />.
	/// </summary>
	public ChangeRoleCommandValidator()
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
