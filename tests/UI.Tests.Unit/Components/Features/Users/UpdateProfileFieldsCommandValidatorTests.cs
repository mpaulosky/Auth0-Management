// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UpdateProfileFieldsCommandValidatorTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using System.Diagnostics.CodeAnalysis;

using FluentValidation.Results;

using UI.Components.Features.Users;

namespace UI.Tests.Unit.Components.Features.Users;

public class UpdateProfileFieldsCommandValidatorTests
{
	private const string UserId = "auth0|ada";

	// Each one character over its field's limit; the email and the picture URL are still well formed.
	private static readonly string s_name301 = new('n', 301);
	private static readonly string s_givenName151 = new('g', 151);
	private static readonly string s_familyName151 = new('f', 151);
	private static readonly string s_nickname301 = new('k', 301);
	private static readonly string s_email255 = "@example.com".PadLeft(255, 'a');
	private static readonly string s_picture2049 = "https://example.com/".PadRight(2049, 'p');

	/// <summary>A command the validator accepts.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum Acceptable
	{
		OnlyTheName,
		OnlyTheEmail,
		OnlyThePicture,
		AllSixFields,
		EveryFieldAtItsLimit,
		OneFieldAndTheRestBlank,
	}

	/// <summary>A command the validator refuses.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum Invalid
	{
		BlankUserId,
		EveryFieldNull,
		EveryFieldBlank,
		EmailWithoutAnAt,
		EmailWithoutALocalPart,
		PictureOverHttp,
		PictureRelative,
		PictureOverFtp,
		PictureJavascript,
		NameOneOverItsLimit,
		GivenNameOneOverItsLimit,
		FamilyNameOneOverItsLimit,
		NicknameOneOverItsLimit,
		EmailOneOverItsLimit,
		PictureOneOverItsLimit,
	}

	public static TheoryData<Acceptable> AcceptableCommands =>
	[
		Acceptable.OnlyTheName, Acceptable.OnlyTheEmail, Acceptable.OnlyThePicture, Acceptable.AllSixFields,
		Acceptable.EveryFieldAtItsLimit, Acceptable.OneFieldAndTheRestBlank,
	];

	public static TheoryData<Invalid, string, string> InvalidCommands => new()
	{
		{ Invalid.BlankUserId, "Profile.UserIdRequired", "Choose a User from the Users page." },
		{ Invalid.EveryFieldNull, "Profile.NothingToChange", "Change at least one Profile Field before saving." },
		{ Invalid.EveryFieldBlank, "Profile.NothingToChange", "Change at least one Profile Field before saving." },
		{ Invalid.EmailWithoutAnAt, "Profile.EmailInvalid", "Enter an email address, such as ada@example.com." },
		{ Invalid.EmailWithoutALocalPart, "Profile.EmailInvalid", "Enter an email address, such as ada@example.com." },
		{
			Invalid.PictureOverHttp, "Profile.PictureInvalid",
			"Enter the picture as an https URL, such as https://example.com/ada.png."
		},
		{
			Invalid.PictureRelative, "Profile.PictureInvalid",
			"Enter the picture as an https URL, such as https://example.com/ada.png."
		},
		{
			Invalid.PictureOverFtp, "Profile.PictureInvalid",
			"Enter the picture as an https URL, such as https://example.com/ada.png."
		},
		{
			Invalid.PictureJavascript, "Profile.PictureInvalid",
			"Enter the picture as an https URL, such as https://example.com/ada.png."
		},
		{ Invalid.NameOneOverItsLimit, "Profile.NameTooLong", "The name can be at most 300 characters." },
		{
			Invalid.GivenNameOneOverItsLimit, "Profile.GivenNameTooLong",
			"The given name can be at most 150 characters."
		},
		{
			Invalid.FamilyNameOneOverItsLimit, "Profile.FamilyNameTooLong",
			"The family name can be at most 150 characters."
		},
		{ Invalid.NicknameOneOverItsLimit, "Profile.NicknameTooLong", "The nickname can be at most 300 characters." },
		{ Invalid.EmailOneOverItsLimit, "Profile.EmailTooLong", "The email can be at most 254 characters." },
		{
			Invalid.PictureOneOverItsLimit, "Profile.PictureTooLong",
			"The picture URL can be at most 2048 characters."
		},
	};

	[Theory]
	[MemberData(nameof(AcceptableCommands))]
	public void Validate_AcceptableFields_IsValid(Acceptable acceptable)
	{
		// Arrange
		UpdateProfileFieldsCommand command = acceptable switch
		{
			Acceptable.OnlyTheName => new(UserId, "Ada Lovelace", null, null, null, null, null),
			Acceptable.OnlyTheEmail => new(UserId, null, null, null, null, null, "ada@example.com"),
			Acceptable.OnlyThePicture => new(UserId, null, null, null, null, "https://example.com/ada.png", null),
			Acceptable.AllSixFields => new(UserId, "Ada Lovelace", "Ada", "Lovelace", "ada",
				"https://example.com/ada.png", "ada@example.com"),
			Acceptable.EveryFieldAtItsLimit => new(UserId, new string('n', 300), new string('g', 150),
				new string('f', 150), new string('k', 300), "https://example.com/".PadRight(2048, 'p'),
				"@example.com".PadLeft(254, 'a')),
			Acceptable.OneFieldAndTheRestBlank => new(UserId, "", "   ", "Lovelace", "\t", "", " "),
			_ => throw new ArgumentOutOfRangeException(nameof(acceptable), acceptable, null),
		};
		UpdateProfileFieldsCommandValidator validator = new();

		// Act
		ValidationResult result = validator.Validate(command);

		// Assert
		result.Errors.Should().BeEmpty();
		result.IsValid.Should().BeTrue();
	}

	[Theory]
	[MemberData(nameof(InvalidCommands))]
	public void Validate_InvalidField_FailsWithItsCodeAndMessage(Invalid invalid, string code, string message)
	{
		// Arrange
		UpdateProfileFieldsCommand command = invalid switch
		{
			Invalid.BlankUserId => new("  ", "Ada Lovelace", null, null, null, null, null),
			Invalid.EveryFieldNull => new(UserId, null, null, null, null, null, null),
			Invalid.EveryFieldBlank => new(UserId, "", " ", "\t", "", "   ", ""),
			Invalid.EmailWithoutAnAt => new(UserId, null, null, null, null, null, "ada.example.com"),
			Invalid.EmailWithoutALocalPart => new(UserId, null, null, null, null, null, "@example.com"),
			Invalid.PictureOverHttp => new(UserId, null, null, null, null, "http://example.com/ada.png", null),
			Invalid.PictureRelative => new(UserId, null, null, null, null, "/ada.png", null),
			Invalid.PictureOverFtp => new(UserId, null, null, null, null, "ftp://example.com/ada.png", null),
			Invalid.PictureJavascript => new(UserId, null, null, null, null, "javascript:alert(1)", null),
			Invalid.NameOneOverItsLimit => new(UserId, s_name301, null, null, null, null, null),
			Invalid.GivenNameOneOverItsLimit => new(UserId, null, s_givenName151, null, null, null, null),
			Invalid.FamilyNameOneOverItsLimit => new(UserId, null, null, s_familyName151, null, null, null),
			Invalid.NicknameOneOverItsLimit => new(UserId, null, null, null, s_nickname301, null, null),
			Invalid.EmailOneOverItsLimit => new(UserId, null, null, null, null, null, s_email255),
			Invalid.PictureOneOverItsLimit => new(UserId, null, null, null, null, s_picture2049, null),
			_ => throw new ArgumentOutOfRangeException(nameof(invalid), invalid, null),
		};
		UpdateProfileFieldsCommandValidator validator = new();

		// Act
		ValidationResult result = validator.Validate(command);

		// Assert
		result.IsValid.Should().BeFalse();
		ValidationFailure failure = result.Errors.Should().ContainSingle().Subject;
		failure.ErrorCode.Should().Be(code);
		failure.ErrorMessage.Should().Be(message);
	}
}
