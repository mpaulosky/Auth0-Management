// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersList.razor.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace UI.Components.Features.Users;

/// <summary>
///   The Users page's live list: every User of the Tenant with their Roles, loaded once in the circuit, and hidden
///   again if the circuit's User stops being an Admin.
/// </summary>
public sealed partial class UsersList
{
	private const string GenericFailureMessage = "The Users couldn't be loaded. Try again later.";

	private const string NotSet = "Not set";

	private const string None = "None";

	private const string CaptionId = "users-table-caption";

	private const string AdminAccessLostMessage =
		"You no longer have Admin access, so the Users are hidden. Reload the page or sign in again.";

	private readonly CancellationTokenSource _loading = new();

	private IReadOnlyList<UserWithRoles>? _users;

	private string? _errorMessage;

	private bool _adminAccessLost;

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
		if (await HasLostAdminAccessAsync().ConfigureAwait(true))
		{
			return;
		}

		Result<IReadOnlyList<UserWithRoles>> result;
		try
		{
			// Back on the renderer's context, which the state below belongs to.
			result = await Handler.HandleAsync(new GetUsersQuery(), _loading.Token).ConfigureAwait(true);
		}
		catch (OperationCanceledException) when (_loading.IsCancellationRequested)
		{
			// The load was cancelled because the page was left or Admin access ended, so there's nothing to show.
			return;
		}

		if (_adminAccessLost)
		{
			// Access ended while the Users loaded; the Management API didn't honor the cancellation in time.
			return;
		}

		if (result.Failure)
		{
			_errorMessage = MessageFor(result.Error?.Code);

			return;
		}

		_users = result.Value ?? [];
	}

	/// <inheritdoc />
	protected override async Task OnParametersSetAsync() =>
		await HasLostAdminAccessAsync().ConfigureAwait(true);

	// No cascading state means no AddCascadingAuthenticationState, which Program.cs always calls: there's nothing to
	// react to, and the router already enforced the Admin policy when the page opened.
	private async Task<bool> HasLostAdminAccessAsync()
	{
		if (_adminAccessLost)
		{
			return true;
		}

		if (AuthenticationState is null)
		{
			return false;
		}

		AuthenticationState state = await AuthenticationState.ConfigureAwait(true);
		bool isAdmin = state.User.Identity?.IsAuthenticated == true && state.User.IsInRole(ApplicationConstants.AdminRole);
		if (isAdmin)
		{
			return false;
		}

		_adminAccessLost = true;
		await _loading.CancelAsync().ConfigureAwait(true);
		_users = null;
		_errorMessage = AdminAccessLostMessage;

		return true;
	}

	// Auth0's own error text went to the log already; the page shows only a fixed message chosen by the code.
	private static string MessageFor(string? code) => code switch
	{
		ManagementApiErrors.RateLimited => ManagementApiErrors.RateLimitedMessage,
		ManagementApiErrors.Forbidden => ManagementApiErrors.ForbiddenMessage,
		ManagementApiErrors.Unavailable => ManagementApiErrors.UnavailableMessage,
		ManagementApiErrors.RoleNotFound => ManagementApiErrors.RoleNotFoundMessage,
		_ => GenericFailureMessage,
	};

	private static string CellTextClass(string? value) =>
		value is null ? "italic text-slate-600 dark:text-slate-300" : "";
}
