// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersListLayoutTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.E2E
// =============================================

using Microsoft.Playwright;

namespace UI.Tests.E2E.Components.Features.Users;

/// <summary>
///   Pins what the Users table's container-query classes do in a real browser: at 1280 px the Name and Email cells
///   wrap so the table fits its region, and at 390 px they keep to one line and the region scrolls sideways.
/// </summary>
public sealed class UsersListLayoutTests(PreviewFixture preview) : IClassFixture<PreviewFixture>
{
	private const string Region = "[role=region][aria-labelledby=users-table-caption]";
	private const string LongName = "Bartholomew Featherstonehaugh-Worthington the Third";

	// The preview's made-up Users with a name; auth0|noname's link names them by email instead.
	private static readonly string[] s_names =
	[
		"Preview Admin",
		"Ada Lovelace",
		LongName,
		"Grace Hopper",
		"Alan Turing",
		"Katherine Johnson",
		"Margaret Hamilton",
	];

	[Fact]
	public async Task UsersTable_At1280Px_FitsItsRegionWithEveryChangeRolesButtonInView()
	{
		// Arrange
		await using IBrowserContext context = await preview.Browser.NewContextAsync(new()
		{
			ViewportSize = new() { Width = 1280, Height = 800 },
		});
		IPage page = await context.NewPageAsync();

		// Act
		ILocator region = await OpenUsersTableAsync(page);

		// Assert
		int scrollWidth = await region.EvaluateAsync<int>("el => el.scrollWidth");
		int clientWidth = await region.EvaluateAsync<int>("el => el.clientWidth");
		scrollWidth.Should().BeLessThanOrEqualTo(clientWidth, "the table fits its region at 1280 px");

		// The long email breaks at its hyphens even without wrap-anywhere, so its width alone doesn't show the class
		// applies: read the Email cells' computed overflow-wrap, which the region's 3xl container query sets.
		string[] emailWraps = await region.Locator("tbody tr > td:nth-child(2)").EvaluateAllAsync<string[]>(
			"cells => cells.map(cell => getComputedStyle(cell).overflowWrap)");
		emailWraps.Should().HaveCount(8).And.AllBe("anywhere", "the Email cells wrap anywhere in a wide region");

		LocatorBoundingBoxResult regionBox = (await region.BoundingBoxAsync())!;
		(regionBox.X + regionBox.Width).Should().BeLessThanOrEqualTo(1280);

		ILocator buttons = region.Locator("tbody tr > td:nth-child(4) button");
		(await buttons.CountAsync()).Should().Be(24);
		List<string?> labels = [];
		foreach (ILocator button in await buttons.AllAsync())
		{
			string? label = await button.GetAttributeAsync("aria-label");
			labels.Add(label);
			LocatorBoundingBoxResult box = (await button.BoundingBoxAsync())!;
			box.X.Should().BeGreaterThanOrEqualTo(regionBox.X, "{0} starts inside the region", label);
			(box.X + box.Width).Should().BeLessThanOrEqualTo(
				regionBox.X + regionBox.Width, "{0} ends inside the region", label);
		}

		labels.Should().Contain([
			$"Assign Admin to {LongName}",
			$"Remove Editor from {LongName}",
			$"Remove Viewer from {LongName}",
		]);
	}

	[Fact]
	public async Task UsersTable_At390Px_ScrollsSidewaysAndKeepsEachNameOnOneLine()
	{
		// Arrange
		await using IBrowserContext context = await preview.Browser.NewContextAsync(new()
		{
			ViewportSize = new() { Width = 390, Height = 844 },
		});
		IPage page = await context.NewPageAsync();

		// Act
		ILocator region = await OpenUsersTableAsync(page);
		await region.EvaluateAsync("el => { el.scrollLeft = 0; }");

		// Assert
		(await region.EvaluateAsync<string>("el => getComputedStyle(el).overflowX")).Should().Be("auto");
		int scrollWidth = await region.EvaluateAsync<int>("el => el.scrollWidth");
		int clientWidth = await region.EvaluateAsync<int>("el => el.clientWidth");
		scrollWidth.Should().BeGreaterThan(clientWidth, "the table is wider than its region at 390 px");

		foreach (string name in s_names)
		{
			double[] measures = await NameLink(region, name).EvaluateAsync<double[]>("""
				a => [
					a.getClientRects().length,
					a.getBoundingClientRect().right,
					a.closest('td').getBoundingClientRect().right,
				]
				""");
			measures[0].Should().Be(1, "{0}'s name shows on one line", name);
			measures[1].Should().BeLessThanOrEqualTo(measures[2], "{0}'s name isn't clipped by its cell", name);
		}

		(await NameLink(region, LongName).TextContentAsync()).Should().Be(LongName);
	}

	// Opening the Admin page sends the Visitor to the preview's sign-in, which signs in the made-up Admin and lands back
	// on the page. The circuit loads the Users, so wait until the region holds all 8 of the preview's Users' rows.
	private async Task<ILocator> OpenUsersTableAsync(IPage page)
	{
		await page.GotoAsync(new Uri(preview.BaseAddress, "/admin/users").ToString());
		await page.WaitForFunctionAsync(
			$"() => document.querySelectorAll('{Region} tbody tr').length === 8");
		return page.Locator(Region);
	}

	private static ILocator NameLink(ILocator region, string name)
	{
		return region.GetByRole(AriaRole.Link, new() { Name = $"Edit the Profile Fields of {name}", Exact = true });
	}
}
