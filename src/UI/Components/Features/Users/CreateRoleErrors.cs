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
}
