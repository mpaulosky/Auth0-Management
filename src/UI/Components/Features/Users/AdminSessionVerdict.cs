// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminSessionVerdict.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

namespace UI.Components.Features.Users;

/// <summary>
///   What <see cref="AdminAccess.CheckSessionAsync" /> decided for a signed-in User's session.
/// </summary>
public enum AdminSessionVerdict
{
	/// <summary>A Visitor or a User without the Admin Role: their session is left alone.</summary>
	NotAdmin,

	/// <summary>Their Admin access ended: the session is signed out.</summary>
	Ended,

	/// <summary>Still an Admin, and their cookie session was checked less than an Interval ago, so not checked now.</summary>
	StillAdminNotChecked,

	/// <summary>
	///   Still an Admin as far as the Tenant answered now, or a transient failure kept their access: a cookie session
	///   records the time of this check and is renewed.
	/// </summary>
	StillAdminChecked,
}
