// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     ProfileFields.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

namespace UI.Components.Features.Users;

/// <summary>
///   A User's Profile Fields: the parts of their Auth0 profile an Admin can change. A <see langword="null" /> field
///   isn't set when read, and isn't sent, so keeps its value in Auth0, when updated.
/// </summary>
/// <param name="Name">The User's full name.</param>
/// <param name="GivenName">The User's given name.</param>
/// <param name="FamilyName">The User's family name.</param>
/// <param name="Nickname">The User's nickname.</param>
/// <param name="Picture">The URL of the User's picture.</param>
/// <param name="Email">The User's email address.</param>
public sealed record ProfileFields(
	string? Name, string? GivenName, string? FamilyName, string? Nickname, string? Picture, string? Email);
