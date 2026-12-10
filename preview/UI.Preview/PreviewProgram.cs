// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     PreviewProgram.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Preview
// =============================================

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace UI.Preview;

// A class rather than top-level statements, whose global Program would clash with the app's.
internal static class PreviewProgram
{
	public static async Task<int> Main()
	{
		if (!PreviewAddress.TryGetLoopbackPort(Environment.GetEnvironmentVariable("ASPNETCORE_URLS"), out int port))
		{
			await Console.Error.WriteLineAsync("preview: set ASPNETCORE_URLS to one loopback URL, such as http://127.0.0.1:5102.")
				.ConfigureAwait(false);
			return 1;
		}

		// WebApplicationFactory looks for the manifest naming the app's content root in the current folder. A test run
		// starts there; dotnet run doesn't.
		Directory.SetCurrentDirectory(AppContext.BaseDirectory);

		PreviewHost host = PreviewHost.Start(port);
		await using (host.ConfigureAwait(false))
		{
			await Console.Out.WriteLineAsync($"preview: serving {host.Address}").ConfigureAwait(false);
			CancellationToken stopping = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
			await Task.Delay(Timeout.Infinite, stopping)
				.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
		}

		return 0;
	}
}
