// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersPage.razor.cs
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
///   The Users page: every User of the Tenant with their Roles, for an Admin.
/// </summary>
public sealed partial class UsersPage
{
	private const string GenericFailureMessage = "The Users couldn't be loaded. Try again later.";

	private const string NotSet = "Not set";

	private const string OutcomeKey = "UsersPage.Outcome";

	private const string AdminAccessLostMessage =
		"You no longer have Admin access, so the Users are hidden. Reload the page or sign in again.";

	private readonly CancellationTokenSource _loading = new();

	private PersistingComponentStateSubscription? _persisting;

	private Outcome? _outcome;

	private IReadOnlyList<UserWithRoles>? _users;

	private string? _errorMessage;

	private bool _adminAccessLost;

	[Inject]
	private PersistentComponentState ApplicationState { get; set; } = default!;

	/// <summary>
	///   The circuit's authentication state. It changes when Admin revalidation fails, and the page then drops the Users
	///   it loaded: the router checked the Admin policy only when the page opened.
	/// </summary>
	[CascadingParameter]
	public Task<AuthenticationState>? AuthenticationState { get; set; }

	/// <inheritdoc />
	public void Dispose()
	{
		_persisting?.Dispose();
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

		_persisting = ApplicationState.RegisterOnPersisting(PersistOutcome);

		// The prerender already loaded the Users and left its outcome, so the interactive render shows it as it is.
		if (ApplicationState.TryTakeFromJson(OutcomeKey, out Outcome? persisted) && persisted is not null)
		{
			Show(persisted);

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
			// The page was left before the Users loaded, so there's nothing to show.
			return;
		}

		if (_adminAccessLost)
		{
			// Access ended while the Users loaded; the Management API didn't honor the cancellation in time.
			return;
		}

		Show(result.Failure ? new Outcome(null, result.Error?.Code) : new Outcome(result.Value ?? [], null));
	}

	private void Show(Outcome outcome)
	{
		_outcome = outcome;
		if (outcome.Users is null)
		{
			_errorMessage = MessageFor(outcome.ErrorCode);

			return;
		}

		_users = outcome.Users;
	}

	private Task PersistOutcome()
	{
		// Only a finished load is worth keeping; a page left mid-load has nothing to hand on.
		if (_outcome is not null)
		{
			ApplicationState.PersistAsJson(OutcomeKey, _outcome);
		}

		return Task.CompletedTask;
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

	// What a load came to: the Users, or (when Users is null) the failure's code, which picks the message shown.
	private sealed record Outcome(IReadOnlyList<UserWithRoles>? Users, string? ErrorCode);
}
