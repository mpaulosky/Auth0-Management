// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     FixedErrors.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using Domain.Abstractions;

using UI.InMemory;

namespace UI.Tests.Unit.Components.Features.Users;

/// <summary>
///   The error an <see cref="InMemoryTenant" /> fails a call with: each code with its fixed
///   <see cref="UI.Components.Features.Users.ManagementApiErrors" /> message, taken from the Tenant's own mapping,
///   <see cref="InMemoryTenant.ErrorFor" />.
/// </summary>
internal static class FixedErrors
{
	public static ResultError For(string code)
	{
		return InMemoryTenant.ErrorFor(code);
	}
}
