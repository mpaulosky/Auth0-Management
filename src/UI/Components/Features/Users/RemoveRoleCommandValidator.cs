// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     RemoveRoleCommandValidator.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

using FluentValidation;

namespace UI.Components.Features.Users;

/// <summary>
///   Validates that a <see cref="RemoveRoleCommand" /> names the User and the Role, to remove a Role from a User.
/// </summary>
public sealed class RemoveRoleCommandValidator : AbstractValidator<RemoveRoleCommand>
{
	/// <summary>
	///   Initializes a new instance of <see cref="RemoveRoleCommandValidator" />.
	/// </summary>
	public RemoveRoleCommandValidator()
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
