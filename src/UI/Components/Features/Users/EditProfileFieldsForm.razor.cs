// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     EditProfileFieldsForm.razor.cs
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
///   The Edit Profile Fields page's live form: one User's six Profile Fields, read in the circuit, each in a text
///   input, and a "Save" button. <see cref="EditProfileFieldsModel" /> holds the state and its order; this renders it
///   and hands it the page's token and the circuit's User.
/// </summary>
public sealed partial class EditProfileFieldsForm
{
	private const string LabelClass = "text-sm font-medium text-slate-800 dark:text-slate-100";

	private const string InputClass =
		"rounded-lg border border-accent-300 bg-white px-3 py-1.5 text-sm text-slate-900 focus-visible:outline-2 " +
		"focus-visible:outline-offset-2 focus-visible:outline-accent-500 dark:border-accent-700 dark:bg-accent-950 " +
		"dark:text-slate-100 dark:focus-visible:outline-accent-300";

	private const string SaveButtonClass =
		"rounded-lg bg-accent-600 px-3 py-1.5 text-sm font-semibold text-white hover:bg-accent-700 " +
		"focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent-500 " +
		"dark:bg-accent-700 dark:hover:bg-accent-600 dark:focus-visible:outline-accent-300 " +
		"aria-disabled:cursor-not-allowed aria-disabled:opacity-50 motion-safe:transition";

	// The amber warning keeps its hue, as the Users list's alerts do.
	private const string AlertClass =
		"rounded-2xl border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-800 " +
		"dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-200";

	// Cancelled when the page is left, so the model stops waiting on what it started.
	private readonly CancellationTokenSource _leaving = new();

	/// <summary>
	///   The identifier of the User whose Profile Fields to edit, from the page's address; null or blank when the
	///   address names none.
	/// </summary>
	[Parameter]
	public string? UserId { get; set; }

	/// <summary>
	///   The circuit's authentication state, read at each save, so the handler confirms the User the circuit has then.
	/// </summary>
	[CascadingParameter]
	public Task<AuthenticationState>? AuthenticationState { get; set; }

	// aria-disabled rather than disabled, so the button keeps focus while the save runs. The model ignores a submit
	// meanwhile. "true" or no attribute at all, never a bare boolean.
	private string? SaveAriaDisabled => Model.Saving ? "true" : null;

	/// <inheritdoc />
	public void Dispose()
	{
		_leaving.Cancel();
		_leaving.Dispose();
	}

	/// <inheritdoc />
	protected override Task OnInitializedAsync()
	{
		return Model.LoadAsync(UserId, _leaving.Token);
	}

	// Without a cascading state, which Program.cs always adds, the caller is anonymous and the handler refuses the save.
	private async Task SaveAsync()
	{
		ClaimsPrincipal admin = AuthenticationState is null
			? new ClaimsPrincipal(new ClaimsIdentity())
			: (await AuthenticationState.ConfigureAwait(true)).User;
		await Model.SaveAsync(admin, _leaving.Token).ConfigureAwait(true);
	}
}
