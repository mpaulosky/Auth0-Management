// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     HomeTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.E2E
// =============================================

using Domain.Constants;

using Microsoft.Playwright;

namespace UI.Tests.E2E;

public sealed class HomeTests(AppFixture app) : IClassFixture<AppFixture>
{
	[Fact]
	public async Task Home_Visitor_SeesTheHomeTitleAndTheAppName()
	{
		// Arrange
		await using IBrowserContext context = await app.Browser.NewContextAsync();
		IPage page = await context.NewPageAsync();

		// Act
		await page.GotoAsync(new Uri(app.BaseAddress, "/").ToString());

		// Assert
		(await page.TitleAsync()).Should().Be("Home");
		(await page.GetByRole(AriaRole.Heading, new() { Level = 1 }).TextContentAsync()).Should()
			.Be(ApplicationConstants.AppName);
	}

	[Theory]
	[InlineData(ColorScheme.Light)]
	[InlineData(ColorScheme.Dark)]
	public async Task Home_InEachTheme_LooksLikeItsBaseline(ColorScheme theme)
	{
		// Arrange
		await using IBrowserContext context = await app.Browser.NewContextAsync(new()
		{
			ColorScheme = theme,
			ViewportSize = new() { Width = 1280, Height = 800 },
		});
		IPage page = await context.NewPageAsync();

		// Blazor's script focuses the heading once it runs, so wait for it to settle before the screenshot.
		await page.GotoAsync(new Uri(app.BaseAddress, "/").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

		// The footer shows the year, the Release and the commit the app was built from, which differ between machines
		// and runs. Fixed text keeps the layout and makes the pixels the same everywhere.
		await page.EvaluateAsync("""
			() => {
				const [, year, build] = document.querySelectorAll('footer > span');
				year.textContent = '© 2026 · Built with .NET, Blazor and Tailwind CSS';
				build.textContent = 'Release: v0.0.0 Last Commit: 0000000';
			}
			""");

		// Act
		byte[] png = await page.ScreenshotAsync(new() { FullPage = true });

		// Assert
		await Snapshot.MatchAsync(png, $"Home_{theme}", TestContext.Current.CancellationToken);
	}
}
