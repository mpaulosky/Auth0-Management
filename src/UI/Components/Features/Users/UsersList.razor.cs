// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersList.razor.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using System.Security.Claims;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace UI.Components.Features.Users;

/// <summary>
///   The Users page's live list: every User of the Tenant with their Roles, loaded in the circuit, with a button per
///   Role to assign it to or remove it from each User, a link from each name to the page that edits that User's
///   Profile Fields and a form that creates a Role, and hidden again if the circuit's User stops being an Admin.
///   <see cref="UsersListModel" /> holds the state and its order; this renders it and hands it the page's token.
/// </summary>
public sealed partial class UsersList
{
	private const string NotSet = "Not set";

	private const string None = "None";

	private const string CaptionId = "users-table-caption";

	private const string InputClass =
		"rounded-lg border border-accent-300 bg-white px-3 py-1.5 text-sm text-slate-900 focus-visible:outline-2 " +
		"focus-visible:outline-offset-2 focus-visible:outline-accent-500 dark:border-accent-700 dark:bg-accent-950 " +
		"dark:text-slate-100 dark:focus-visible:outline-accent-300";

	private const string CreateButtonClass =
		"rounded-lg bg-accent-600 px-3 py-1.5 text-sm font-semibold text-white hover:bg-accent-700 " +
		"focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent-500 " +
		"dark:bg-accent-700 dark:hover:bg-accent-600 dark:focus-visible:outline-accent-300 " +
		"aria-disabled:cursor-not-allowed aria-disabled:opacity-50 motion-safe:transition";

	// The amber warning keeps its hue, as the list's other alerts do.
	private const string CreateAlertClass =
		"basis-full rounded-2xl border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-800 " +
		"dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-200";

	private const string NameLinkClass =
		"rounded text-accent-700 underline underline-offset-2 hover:text-accent-800 focus-visible:outline-2 " +
		"focus-visible:outline-offset-2 focus-visible:outline-accent-500 dark:text-accent-300 " +
		"dark:hover:text-accent-200 dark:focus-visible:outline-accent-300";

	// Cancelled when the page is left or Admin access ends, so the model stops waiting on what it started.
	private readonly CancellationTokenSource _loading = new();

	/// <summary>
	///   The circuit's authentication state. It changes when Admin revalidation fails, and the list then drops the Users
	///   it loaded: the router checked the Admin policy only when the page opened.
	/// </summary>
	[CascadingParameter]
	public Task<AuthenticationState>? AuthenticationState { get; set; }

	/// <inheritdoc />
	public void Dispose()
	{
		_loading.Cancel();
		_loading.Dispose();
	}

	/// <inheritdoc />
	protected override async Task OnInitializedAsync()
	{
		ClaimsPrincipal? principal = await PrincipalAsync().ConfigureAwait(true);
		await Model.LoadAsync(principal, _loading.Token).ConfigureAwait(true);
	}

	/// <inheritdoc />
	protected override async Task OnParametersSetAsync()
	{
		ClaimsPrincipal? principal = await PrincipalAsync().ConfigureAwait(true);
		if (principal is not null && Model.AccessChanged(principal))
		{
			await _loading.CancelAsync().ConfigureAwait(true);
		}
	}

	// No cascading state means no AddCascadingAuthenticationState, which Program.cs always calls: there's nothing to
	// react to, and the router already enforced the Admin policy when the page opened.
	private async Task<ClaimsPrincipal?> PrincipalAsync()
	{
		if (AuthenticationState is null)
		{
			return null;
		}

		AuthenticationState state = await AuthenticationState.ConfigureAwait(true);

		return state.User;
	}

	private Task ChangeRoleAsync(UserWithRoles user, RoleSummary role) =>
		Model.ChangeRoleAsync(user, role, _loading.Token);

	private Task CreateRoleAsync() => Model.CreateRoleAsync(_loading.Token);

	// As for the Role buttons: aria-disabled, so the button keeps focus while the creation or a Role change runs. The
	// model ignores a submit meanwhile.
	private string? CreateAriaDisabled => Model.Creating || Model.Changing ? "true" : null;

	// aria-disabled rather than disabled, so the clicked button keeps focus while the change runs. "true" or no
	// attribute at all, never a bare boolean.
	private string? AriaDisabled(UserWithRoles user, RoleSummary role) =>
		Model.IsDisabled(user, role) ? "true" : null;

	// The Edit Profile Fields page for this User. Their identifier is escaped: it holds a "|", and may hold more.
	private static string ProfileFieldsHref(UserWithRoles user) =>
		$"admin/users/profile-fields?user={Uri.EscapeDataString(user.Id)}";

	// The link's text is the name, which several Users can share or none have, so its label says what it does.
	private static string ProfileFieldsLabel(UserWithRoles user) =>
		$"Edit the Profile Fields of {user.Name ?? user.Email ?? user.Id}";

	private static string ButtonLabel(UserWithRoles user, RoleSummary role, bool holds)
	{
		string who = user.Name ?? user.Email ?? user.Id;

		return holds ? $"Remove {role.Name} from {who}" : $"Assign {role.Name} to {who}";
	}

	private static string ButtonClass(bool holds) =>
		"rounded-lg px-2.5 py-1 text-xs font-semibold focus-visible:outline-2 focus-visible:outline-offset-2 " +
		"focus-visible:outline-accent-500 dark:focus-visible:outline-accent-300 aria-disabled:cursor-not-allowed " +
		"motion-safe:transition " +
		(holds
			// Aria-disabled, the Light Theme shows a flat pale fill at full opacity; the Dark Theme keeps its dimmed fill.
			? "bg-accent-600 text-white hover:bg-accent-700 dark:bg-accent-700 dark:hover:bg-accent-600 " +
			"aria-disabled:bg-accent-100 aria-disabled:text-slate-700 aria-disabled:hover:bg-accent-100 " +
			"dark:aria-disabled:bg-accent-700 dark:aria-disabled:text-white dark:aria-disabled:hover:bg-accent-600 " +
			"dark:aria-disabled:opacity-50"
			: "border border-accent-300 text-slate-800 hover:bg-accent-200 dark:border-accent-700 dark:text-slate-100 " +
			"dark:hover:bg-accent-800 aria-disabled:opacity-50 aria-disabled:hover:bg-transparent " +
			"dark:aria-disabled:hover:bg-transparent");

	// Stripes by the User's position in the list, not CSS even:, so an alert row doesn't shift the stripes below it; the
	// alert row takes its User's stripe so it reads as part of that row.
	private static string? RowStripeClass(int index) =>
		index % 2 == 1 ? "bg-accent-50 dark:bg-accent-950/30" : null;

	private static string CellTextClass(string? value) =>
		value is null ? "italic text-slate-600 dark:text-slate-300" : "";
}
