// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UpdateProfileFieldsCommandValidator.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using System.Linq.Expressions;

using FluentValidation;

namespace UI.Components.Features.Users;

/// <summary>
///   Validates an <see cref="UpdateProfileFieldsCommand" />: it names a User, sets at least one Profile Field, and
///   each field it sets is within the app's maximum length, with an email that is an email address and a picture that
///   is an absolute <c>https</c> URL. A null or blank field isn't set, so no rule applies to it. A command fails with
///   one error at most: its first.
/// </summary>
public sealed class UpdateProfileFieldsCommandValidator : AbstractValidator<UpdateProfileFieldsCommand>
{
	/// <summary>The most characters a name or a nickname can have.</summary>
	public const int NameMaxLength = 300;

	/// <summary>The most characters a given name or a family name can have.</summary>
	public const int NamePartMaxLength = 150;

	/// <summary>The most characters an email can have.</summary>
	public const int EmailMaxLength = 254;

	/// <summary>The most characters a picture URL can have.</summary>
	public const int PictureMaxLength = 2048;

	/// <summary>
	///   Initializes a new instance of <see cref="UpdateProfileFieldsCommandValidator" />.
	/// </summary>
	public UpdateProfileFieldsCommandValidator()
	{
		// The page shows one failure at a time, so the first rule that fails is the command's only error.
		ClassLevelCascadeMode = CascadeMode.Stop;

		RuleFor(command => command.UserId)
			.Must(userId => !string.IsNullOrWhiteSpace(userId))
			.WithErrorCode(ProfileFieldErrors.UserIdRequired)
			.WithMessage(ProfileFieldErrors.UserIdRequiredMessage);

		RuleFor(command => command)
			.Must(command => IsSet(command.Name) || IsSet(command.GivenName) || IsSet(command.FamilyName) ||
				IsSet(command.Nickname) || IsSet(command.Picture) || IsSet(command.Email))
			.WithErrorCode(ProfileFieldErrors.NothingToChange)
			.WithMessage(ProfileFieldErrors.NothingToChangeMessage);

		AtMost(command => command.Name, NameMaxLength, ProfileFieldErrors.NameTooLong,
			ProfileFieldErrors.NameTooLongMessage);
		AtMost(command => command.GivenName, NamePartMaxLength, ProfileFieldErrors.GivenNameTooLong,
			ProfileFieldErrors.GivenNameTooLongMessage);
		AtMost(command => command.FamilyName, NamePartMaxLength, ProfileFieldErrors.FamilyNameTooLong,
			ProfileFieldErrors.FamilyNameTooLongMessage);
		AtMost(command => command.Nickname, NameMaxLength, ProfileFieldErrors.NicknameTooLong,
			ProfileFieldErrors.NicknameTooLongMessage);
		AtMost(command => command.Email, EmailMaxLength, ProfileFieldErrors.EmailTooLong,
			ProfileFieldErrors.EmailTooLongMessage);
		AtMost(command => command.Picture, PictureMaxLength, ProfileFieldErrors.PictureTooLong,
			ProfileFieldErrors.PictureTooLongMessage);

		RuleFor(command => command.Email)
			.EmailAddress()
			.WithErrorCode(ProfileFieldErrors.EmailInvalid)
			.WithMessage(ProfileFieldErrors.EmailInvalidMessage)
			.When(command => IsSet(command.Email));

		RuleFor(command => command.Picture)
			.Must(IsHttpsUrl)
			.WithErrorCode(ProfileFieldErrors.PictureInvalid)
			.WithMessage(ProfileFieldErrors.PictureInvalidMessage)
			.When(command => IsSet(command.Picture));
	}

	private static bool IsSet(string? value)
	{
		return !string.IsNullOrWhiteSpace(value);
	}

	// Only https: the picture's URL ends up in an img element, so no http, no other scheme and nothing relative.
	private static bool IsHttpsUrl(string? value)
	{
		return Uri.TryCreate(value, UriKind.Absolute, out Uri? url) &&
			string.Equals(url.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal);
	}

	private void AtMost(Expression<Func<UpdateProfileFieldsCommand, string?>> field, int maxLength, string code,
		string message)
	{
		RuleFor(field)
			.Must(value => !IsSet(value) || value!.Length <= maxLength) // IsSet is false for null.
			.WithErrorCode(code)
			.WithMessage(message);
	}
}
