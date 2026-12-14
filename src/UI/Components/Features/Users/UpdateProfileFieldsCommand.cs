// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UpdateProfileFieldsCommand.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

namespace UI.Components.Features.Users;

/// <summary>
///   Asks to change a User's Profile Fields. A field that is <see langword="null" /> or blank is left as it is in
///   Auth0: this can't clear a field.
/// </summary>
/// <param name="UserId">The identifier of the User to change.</param>
/// <param name="Name">The new full name, or null or blank to keep it.</param>
/// <param name="GivenName">The new given name, or null or blank to keep it.</param>
/// <param name="FamilyName">The new family name, or null or blank to keep it.</param>
/// <param name="Nickname">The new nickname, or null or blank to keep it.</param>
/// <param name="Picture">The new picture URL, absolute and <c>https</c>, or null or blank to keep it.</param>
/// <param name="Email">The new email address, or null or blank to keep it.</param>
public sealed record UpdateProfileFieldsCommand(string UserId, string? Name, string? GivenName, string? FamilyName,
	string? Nickname, string? Picture, string? Email);
