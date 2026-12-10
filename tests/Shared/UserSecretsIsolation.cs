// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UserSecretsIsolation.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  Shared
// =============================================

using System.Runtime.CompilerServices;

namespace Tests.Shared;

/// <summary>
///   Keeps the developer's user secrets out of the tests, so a run behaves as it does in CI and can't pick up real
///   Auth0 credentials.
/// </summary>
internal static class UserSecretsIsolation
{
	// .NET looks for user secrets under APPDATA when it's set. Pointing it at a folder that never exists hides them from
	// every host a test starts, and from the app processes the AppHost launches, which inherit the variable. Environment
	// variables still work, which is how CI supplies settings.
	[ModuleInitializer]
	internal static void HideUserSecrets()
	{
		Environment.SetEnvironmentVariable("APPDATA", Path.Combine(AppContext.BaseDirectory, "no-user-secrets"));
	}
}
