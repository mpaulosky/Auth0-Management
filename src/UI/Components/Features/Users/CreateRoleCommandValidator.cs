// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     CreateRoleCommandValidator.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using FluentValidation;

namespace UI.Components.Features.Users;

/// <summary>
///   Validates that a <see cref="CreateRoleCommand" /> names the Role to create.
/// </summary>
public sealed class CreateRoleCommandValidator : AbstractValidator<CreateRoleCommand>
{
	/// <summary>
	///   Initializes a new instance of <see cref="CreateRoleCommandValidator" />.
	/// </summary>
	public CreateRoleCommandValidator()
	{
		RuleFor(command => command.Name)
			.Must(name => !string.IsNullOrWhiteSpace(name))
			.WithErrorCode(CreateRoleErrors.NameRequired)
			.WithMessage(CreateRoleErrors.NameRequiredMessage);
	}
}
