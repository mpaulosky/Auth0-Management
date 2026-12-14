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
///   Validates that a <see cref="CreateRoleCommand" /> names the Role to create, and that its name and optional
///   description, each counted after trimming as <see cref="CreateRoleHandler" /> sends them, fit their limits.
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

		// A blank name already fails above, so it isn't measured too.
		RuleFor(command => command.Name)
			.Must(name => name.Trim().Length <= CreateRoleErrors.NameMaxLength)
			.When(command => !string.IsNullOrWhiteSpace(command.Name))
			.WithErrorCode(CreateRoleErrors.NameTooLong)
			.WithMessage(CreateRoleErrors.NameTooLongMessage);

		// The When below skips a null description, so the rule never sees one.
		RuleFor(command => command.Description)
			.Must(description => description!.Trim().Length <= CreateRoleErrors.DescriptionMaxLength)
			.When(command => !string.IsNullOrWhiteSpace(command.Description))
			.WithErrorCode(CreateRoleErrors.DescriptionTooLong)
			.WithMessage(CreateRoleErrors.DescriptionTooLongMessage);
	}
}
