// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminRevalidationOptions.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using System.ComponentModel.DataAnnotations;

namespace UI.Components.Features.Users;

/// <summary>
///   How often an open interactive page, and each cookie session's requests, check that the signed-in Admin still
///   holds the Admin Role in the Tenant, bound from the optional <c>AdminRevalidation</c> section and validated on
///   startup.
/// </summary>
public sealed class AdminRevalidationOptions
{
	/// <summary>
	///   The configuration section these options bind from.
	/// </summary>
	public const string SectionName = "AdminRevalidation";

	/// <summary>
	///   The time between two checks of one circuit, from 1 to 30 minutes; 10 minutes when it's unset. It also limits
	///   the request-time check to one Management API check per cookie session per Interval, though requests already in
	///   flight when a check falls due may each make one. Shorter ends a removed Admin's access sooner, but each check
	///   of an open Admin circuit or an Admin's cookie session reads the Admin's own Roles: one Management API request,
	///   more only when they hold 100 or more Roles.
	/// </summary>
	[Range(typeof(TimeSpan), "00:01:00", "00:30:00",
		ErrorMessage = "AdminRevalidation:Interval must be from 00:01:00 to 00:30:00 (1 to 30 minutes).")]
	public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(10);
}
