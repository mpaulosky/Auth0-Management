// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     CreateRoleErrors.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

namespace UI.Components.Features.Users;

/// <summary>
///   The stable codes, and their fixed messages, with which creating a Role fails before any Management API call.
/// </summary>
public static class CreateRoleErrors
{
	/// <summary>The command has no Role name, or a blank one.</summary>
	public const string NameRequired = "Role.NameRequired";

	/// <summary>The message for <see cref="NameRequired" />.</summary>
	public const string NameRequiredMessage = "Enter a name for the Role.";

	/// <summary>The most characters a Role's name may have, counted after trimming.</summary>
	public const int NameMaxLength = 50;

	/// <summary>The most characters a Role's description may have, counted after trimming.</summary>
	public const int DescriptionMaxLength = 140;

	/// <summary>The command's Role name, trimmed, is longer than <see cref="NameMaxLength" /> characters.</summary>
	public const string NameTooLong = "Role.NameTooLong";

	/// <summary>The message for <see cref="NameTooLong" />.</summary>
	public const string NameTooLongMessage = "Enter a Role name of at most 50 characters.";

	/// <summary>
	///   The command's description, trimmed, is longer than <see cref="DescriptionMaxLength" /> characters.
	/// </summary>
	public const string DescriptionTooLong = "Role.DescriptionTooLong";

	/// <summary>The message for <see cref="DescriptionTooLong" />.</summary>
	public const string DescriptionTooLongMessage = "Enter a description of at most 140 characters.";
}
