// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersList.razor.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace UI.Components.Features.Users;

/// <summary>
///   The Users page's live list: every User of the Tenant with their Roles, loaded in the circuit, with a button per
///   Role to assign it to or remove it from each User, and hidden again if the circuit's User stops being an Admin.
/// </summary>
public sealed partial class UsersList
{
	private const string GenericFailureMessage = "The Users couldn't be loaded. Try again later.";

	private const string GenericChangeFailureMessage = "The Role couldn't be changed. Try again later.";

	private const string ReloadFailureMessage =
		"The Role was changed, but the list couldn't be refreshed. Reload the page later to see the change.";

	private const string NotSet = "Not set";

	private const string None = "None";

	private const string CaptionId = "users-table-caption";

	private const string AdminAccessLostMessage =
		"You no longer have Admin access, so the Users are hidden. Reload the page or sign in again.";

	private readonly CancellationTokenSource _loading = new();

	private IReadOnlyList<UserWithRoles>? _users;

	private IReadOnlyList<RoleSummary> _roles = [];

	// The signed-in Admin, passed to the Role change handlers; anonymous until the authentication state is read.
	private ClaimsPrincipal _admin = new(new ClaimsIdentity());

	private bool _changing;

	// The User whose Role button started the last change; the change's alert shows in a row under theirs.
	private string? _changedUserId;

	private ResultError? _changeError;

	// The Role change succeeded but the list loaded after it failed, so the list shows what it held before the change.
	private bool _reloadFailed;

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

		await LoadAsync().ConfigureAwait(true);
	}

	/// <inheritdoc />
	protected override async Task OnParametersSetAsync() =>
		await HasLostAdminAccessAsync().ConfigureAwait(true);

	// A reload after a Role change keeps the list it already shows when it fails; only the first load's failure
	// replaces the list with the load error.
	private async Task LoadAsync(bool reload = false)
	{
		Result<UsersAndRoles> result;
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
			if (reload)
			{
				_reloadFailed = true;

				return;
			}

			_errorMessage = MessageFor(result.Error?.Code);

			return;
		}

		_users = result.Value?.Users ?? [];
		_roles = result.Value?.Roles ?? [];
	}

	// Runs one change at a time: every Role button is aria-disabled while it runs, and a click on an aria-disabled
	// button is ignored. A success loads the list again, so it shows what Auth0 now holds, or keeps the list with a
	// fixed message if that load fails; a failure keeps the list and shows the code with its fixed message. Either
	// message shows in a row under the clicked User's row.
	private async Task ChangeRoleAsync(UserWithRoles user, RoleSummary role, bool holds)
	{
		if (_adminAccessLost || IsDisabled(user, role, holds))
		{
			return;
		}

		_changing = true;
		_changedUserId = user.Id;
		_changeError = null;
		_reloadFailed = false;
		try
		{
			Result result = holds
				? await RemoveHandler.HandleAsync(new RemoveRoleCommand(user.Id, role.Id), _admin, _loading.Token)
					.ConfigureAwait(true)
				: await AssignHandler.HandleAsync(new AssignRoleCommand(user.Id, role.Id), _admin, _loading.Token)
					.ConfigureAwait(true);
			// The page was left or Admin access ended while the change ran, and the handler finished anyway. After Dispose
			// the token source is gone, so there's no reload; IsCancellationRequested is still safe to read.
			if (_adminAccessLost || _loading.IsCancellationRequested)
			{
				return;
			}

			if (result.Failure)
			{
				string code = result.Error?.Code ?? string.Empty;
				_changeError = new ResultError(code, ChangeMessageFor(code));

				return;
			}

			await LoadAsync(reload: true).ConfigureAwait(true);
		}
		catch (OperationCanceledException) when (_loading.IsCancellationRequested)
		{
			// The page was left or Admin access ended while the change ran, so there's nothing to show.
		}
		finally
		{
			_changing = false;
		}
	}

	// Role names are unique within a Tenant, so the name the User's row lists is this Role.
	private static bool Holds(UserWithRoles user, RoleSummary role) =>
		user.Roles.Contains(role.Name, StringComparer.Ordinal);

	// The handler refuses the Admin's own Admin Role as well; ignoring the click saves a request that can only fail.
	private bool IsDisabled(UserWithRoles user, RoleSummary role, bool holds) =>
		_changing ||
		(holds &&
			string.Equals(role.Name, ApplicationConstants.AdminRole, StringComparison.Ordinal) &&
			string.Equals(user.Id, _admin.FindFirst(ClaimTypes.NameIdentifier)?.Value, StringComparison.Ordinal));

	// aria-disabled rather than disabled, so the clicked button keeps focus while the change runs. "true" or no
	// attribute at all, never a bare boolean.
	private string? AriaDisabled(UserWithRoles user, RoleSummary role, bool holds) =>
		IsDisabled(user, role, holds) ? "true" : null;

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
		_admin = state.User;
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

	// As for a load, the page shows only the fixed message chosen by the code, never the failure's own text.
	private static string ChangeMessageFor(string code) => code switch
	{
		ManagementApiErrors.UserNotFound => ManagementApiErrors.UserNotFoundMessage,
		ManagementApiErrors.RoleNotFound => ManagementApiErrors.RoleNotFoundMessage,
		ManagementApiErrors.RateLimited => ManagementApiErrors.RateLimitedMessage,
		ManagementApiErrors.Forbidden => ManagementApiErrors.ForbiddenMessage,
		ManagementApiErrors.Unavailable => ManagementApiErrors.UnavailableMessage,
		RoleChangeErrors.OwnAdminRemoval => RoleChangeErrors.OwnAdminRemovalMessage,
		RoleChangeErrors.LastAdminRemoval => RoleChangeErrors.LastAdminRemovalMessage,
		RoleChangeErrors.AdminRequired => RoleChangeErrors.AdminRequiredMessage,
		RoleChangeErrors.UserIdRequired => RoleChangeErrors.UserIdRequiredMessage,
		RoleChangeErrors.RoleIdRequired => RoleChangeErrors.RoleIdRequiredMessage,
		_ => GenericChangeFailureMessage,
	};

	// Stripes by the User's position in the list, not CSS even:, so an alert row doesn't shift the stripes below it; the
	// alert row takes its User's stripe so it reads as part of that row.
	private static string? RowStripeClass(int index) =>
		index % 2 == 1 ? "bg-accent-50 dark:bg-accent-950/30" : null;

	private static string CellTextClass(string? value) =>
		value is null ? "italic text-slate-600 dark:text-slate-300" : "";
}
