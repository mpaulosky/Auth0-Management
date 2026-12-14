// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ProfileFieldErrors.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using System.Collections.Frozen;

namespace UI.Components.Features.Users;

/// <summary>
///   The stable codes, and their fixed messages, with which reading or changing a User's Profile Fields fails before
///   any Management API call.
/// </summary>
public static class ProfileFieldErrors
{
	/// <summary>The request names no User.</summary>
	public const string UserIdRequired = "Profile.UserIdRequired";

	/// <summary>The command sets no Profile Field: each one is null or blank.</summary>
	public const string NothingToChange = "Profile.NothingToChange";

	/// <summary>The email isn't an email address.</summary>
	public const string EmailInvalid = "Profile.EmailInvalid";

	/// <summary>The picture isn't an absolute <c>https</c> URL.</summary>
	public const string PictureInvalid = "Profile.PictureInvalid";

	/// <summary>The name is longer than the app allows.</summary>
	public const string NameTooLong = "Profile.NameTooLong";

	/// <summary>The given name is longer than the app allows.</summary>
	public const string GivenNameTooLong = "Profile.GivenNameTooLong";

	/// <summary>The family name is longer than the app allows.</summary>
	public const string FamilyNameTooLong = "Profile.FamilyNameTooLong";

	/// <summary>The nickname is longer than the app allows.</summary>
	public const string NicknameTooLong = "Profile.NicknameTooLong";

	/// <summary>The email is longer than the app allows.</summary>
	public const string EmailTooLong = "Profile.EmailTooLong";

	/// <summary>The picture URL is longer than the app allows.</summary>
	public const string PictureTooLong = "Profile.PictureTooLong";

	/// <summary>The message for <see cref="UserIdRequired" />.</summary>
	public const string UserIdRequiredMessage = "Choose a User from the Users page.";

	/// <summary>The message for <see cref="NothingToChange" />.</summary>
	public const string NothingToChangeMessage = "Change at least one Profile Field before saving.";

	/// <summary>The message for <see cref="EmailInvalid" />.</summary>
	public const string EmailInvalidMessage = "Enter an email address, such as ada@example.com.";

	/// <summary>The message for <see cref="PictureInvalid" />.</summary>
	public const string PictureInvalidMessage =
		"Enter the picture as an https URL, such as https://example.com/ada.png.";

	/// <summary>The message for <see cref="NameTooLong" />.</summary>
	public const string NameTooLongMessage = "The name can be at most 300 characters.";

	/// <summary>The message for <see cref="GivenNameTooLong" />.</summary>
	public const string GivenNameTooLongMessage = "The given name can be at most 150 characters.";

	/// <summary>The message for <see cref="FamilyNameTooLong" />.</summary>
	public const string FamilyNameTooLongMessage = "The family name can be at most 150 characters.";

	/// <summary>The message for <see cref="NicknameTooLong" />.</summary>
	public const string NicknameTooLongMessage = "The nickname can be at most 300 characters.";

	/// <summary>The message for <see cref="EmailTooLong" />.</summary>
	public const string EmailTooLongMessage = "The email can be at most 254 characters.";

	/// <summary>The message for <see cref="PictureTooLong" />.</summary>
	public const string PictureTooLongMessage = "The picture URL can be at most 2048 characters.";

	// Every code of this class with its message: the allow-list a page shows a message from.
	private static readonly FrozenDictionary<string, string> s_messages = new Dictionary<string, string>
	{
		[UserIdRequired] = UserIdRequiredMessage,
		[NothingToChange] = NothingToChangeMessage,
		[EmailInvalid] = EmailInvalidMessage,
		[PictureInvalid] = PictureInvalidMessage,
		[NameTooLong] = NameTooLongMessage,
		[GivenNameTooLong] = GivenNameTooLongMessage,
		[FamilyNameTooLong] = FamilyNameTooLongMessage,
		[NicknameTooLong] = NicknameTooLongMessage,
		[EmailTooLong] = EmailTooLongMessage,
		[PictureTooLong] = PictureTooLongMessage,
	}.ToFrozenDictionary(StringComparer.Ordinal);

	/// <summary>
	///   Finds the fixed message of one of this class's codes.
	/// </summary>
	/// <param name="code">A failure's code.</param>
	/// <returns>The code's message, or <see langword="null" /> when the code isn't one of this class's.</returns>
	public static string? MessageFor(string code)
	{
		ArgumentNullException.ThrowIfNull(code);

		return s_messages.GetValueOrDefault(code);
	}
}
