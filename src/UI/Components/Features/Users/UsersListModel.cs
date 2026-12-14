// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersListModel.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

namespace UI.Components.Features.Users;

/// <summary>
///   The Users page's state and the order of what it does: load the Users with their Roles, change one User's Role or
///   create a Role and load the list again, and drop the Users once the circuit's User stops being an Admin.
///   <see cref="UsersList" /> only renders it. One per visit to the page (transient), so a change still running from
///   an earlier visit in the same circuit can't write into the next one.
/// </summary>
/// <remarks>
///   Its calls run on the renderer's context and resume on it, since the state they set is what the next render reads.
///   Each takes the page's <see cref="CancellationToken" />: once the page is left, a call that finishes anyway changes
///   nothing. A failure shows only the fixed message its code is allowed (ADR-0001), never the failure's own text.
/// </remarks>
/// <param name="getUsers">Loads the Users and Roles, through the cache every Admin shares.</param>
/// <param name="changeRole">Assigns or removes a Role, and has the cache load again.</param>
/// <param name="createRole">Creates a Role, and has the cache load again.</param>
public sealed class UsersListModel(GetUsersHandler getUsers, ChangeRoleHandler changeRole,
	CreateRoleHandler createRole)
{
	/// <summary>The message for a failed load whose code has no message of its own.</summary>
	public const string GenericFailureMessage = "The Users couldn't be loaded. Try again later.";

	/// <summary>The message for a failed Role change whose code has no message of its own.</summary>
	public const string GenericChangeFailureMessage = "The Role couldn't be changed. Try again later.";

	/// <summary>The message for a Role change that succeeded when the list loaded after it failed.</summary>
	public const string ReloadFailureMessage =
		"The Role was changed, but the list couldn't be refreshed. Reload the page later to see the change.";

	/// <summary>The message for a failed Role creation whose code has no message of its own.</summary>
	public const string GenericCreateFailureMessage = "The Role couldn't be created. Try again later.";

	/// <summary>The message for a Role creation that succeeded when the list loaded after it failed.</summary>
	public const string CreateReloadFailureMessage =
		"The Role was created, but the list couldn't be refreshed. Reload the page later to see it.";

	/// <summary>The message that replaces the Users once the circuit's User is no longer an Admin.</summary>
	public const string AdminAccessLostMessage =
		"You no longer have Admin access, so the Users are hidden. Reload the page or sign in again.";

	// The signed-in Admin, passed to the Role change handler; anonymous until an authentication state is given.
	private ClaimsPrincipal _admin = new(new ClaimsIdentity());

	/// <summary>The Users with their Roles; <see langword="null" /> until loaded, after a failed first load, or once
	///   access is lost.</summary>
	public IReadOnlyList<UserWithRoles>? Users { get; private set; }

	/// <summary>Every Role of the Tenant, each a button in every User's row.</summary>
	public IReadOnlyList<RoleSummary> Roles { get; private set; } = [];

	/// <summary>The message that shows instead of the list: a failed first load's, or lost access's.</summary>
	public string? ErrorMessage { get; private set; }

	/// <summary>Whether the list is still loading: nothing to show yet, list or message.</summary>
	public bool IsLoading => Users is null && ErrorMessage is null;

	/// <summary>Whether the circuit's User stopped being an Admin. It doesn't come back for this visit.</summary>
	public bool AccessLost { get; private set; }

	/// <summary>Whether a Role change is running; every Role button is disabled meanwhile.</summary>
	public bool Changing { get; private set; }

	/// <summary>The User whose Role button started the last change; its alert shows under their row.</summary>
	public string? ChangedUserId { get; private set; }

	/// <summary>The last change's failure, its code with the fixed message the code is allowed.</summary>
	public ResultError? ChangeError { get; private set; }

	/// <summary>Whether the last change succeeded but the list loaded after it failed, so it shows what it held
	///   before.</summary>
	public bool ReloadFailed { get; private set; }

	/// <summary>The name typed for a new Role; emptied once the Role is created.</summary>
	public string NewRoleName { get; set; } = string.Empty;

	/// <summary>The optional description typed for a new Role; emptied once the Role is created.</summary>
	public string NewRoleDescription { get; set; } = string.Empty;

	/// <summary>Whether a Role creation is running; the "Create Role" button is disabled meanwhile.</summary>
	public bool Creating { get; private set; }

	/// <summary>The last creation's failure, its code with the fixed message the code is allowed.</summary>
	public ResultError? CreateError { get; private set; }

	/// <summary>Whether the last creation succeeded but the list loaded after it failed, so it shows what it held
	///   before.</summary>
	public bool CreateReloadFailed { get; private set; }

	/// <summary>Whether <paramref name="user" /> holds <paramref name="role" />.</summary>
	/// <param name="user">A User from the list.</param>
	/// <param name="role">A Role from the list.</param>
	/// <returns><see langword="true" /> when the User's Roles name it exactly.</returns>
	public static bool Holds(UserWithRoles user, RoleSummary role)
	{
		ArgumentNullException.ThrowIfNull(user);
		ArgumentNullException.ThrowIfNull(role);

		// Role names are unique within a Tenant, so the name the User's row lists is this Role.
		return user.Roles.Contains(role.Name, StringComparer.Ordinal);
	}

	/// <summary>
	///   Whether the button that assigns or removes <paramref name="role" /> for <paramref name="user" /> is disabled:
	///   while a change runs, and for the Admin's own Admin Role, which <see cref="ChangeRoleHandler" /> would refuse.
	/// </summary>
	/// <param name="user">A User from the list.</param>
	/// <param name="role">A Role from the list.</param>
	/// <returns><see langword="true" /> when a click does nothing.</returns>
	public bool IsDisabled(UserWithRoles user, RoleSummary role)
	{
		ArgumentNullException.ThrowIfNull(user);
		ArgumentNullException.ThrowIfNull(role);

		return Changing || CommandFor(user, role).RemovesOwnAdminRole(role.Name, _admin);
	}

	/// <summary>
	///   Opens the page: checks <paramref name="admin" /> is still an Admin, then loads the Users. A failure shows its
	///   code's fixed message instead of the list.
	/// </summary>
	/// <param name="admin">The circuit's User, or <see langword="null" /> when the app has no authentication state to
	///   give, so the router's Admin check when the page opened is the only one.</param>
	/// <param name="cancellationToken">The page's token, cancelled when the page is left or access is lost.</param>
	/// <returns>A task that completes once the list loaded, failed, or the page stopped waiting.</returns>
	public async Task LoadAsync(ClaimsPrincipal? admin, CancellationToken cancellationToken)
	{
		if (admin is not null && AccessChanged(admin))
		{
			return;
		}

		await LoadListAsync(reload: false, cancellationToken).ConfigureAwait(true);
	}

	/// <summary>
	///   Assigns <paramref name="role" /> to <paramref name="user" />, or removes it when they hold it, one change at a
	///   time. A success loads the list again, or keeps it with <see cref="ReloadFailed" /> if that load fails; a
	///   failure keeps the list and sets <see cref="ChangeError" />. A disabled button's change does nothing.
	/// </summary>
	/// <param name="user">The User whose row the button is in.</param>
	/// <param name="role">The button's Role.</param>
	/// <param name="cancellationToken">The page's token, cancelled when the page is left or access is lost.</param>
	/// <returns>A task that completes once the change and the load after it finished, or the page stopped waiting.</returns>
	public async Task ChangeRoleAsync(UserWithRoles user, RoleSummary role, CancellationToken cancellationToken)
	{
		if (AccessLost || IsDisabled(user, role))
		{
			return;
		}

		Changing = true;
		ChangedUserId = user.Id;
		ChangeError = null;
		ReloadFailed = false;
		try
		{
			Result result = await changeRole.HandleAsync(CommandFor(user, role), _admin, cancellationToken)
				.ConfigureAwait(true);
			// The page was left or access ended while the change ran, and the handler finished anyway.
			if (AccessLost || cancellationToken.IsCancellationRequested)
			{
				return;
			}

			if (result.Failure)
			{
				string code = result.Error?.Code ?? string.Empty;
				ChangeError = new ResultError(code, ChangeMessageFor(code));

				return;
			}

			ReloadFailed = !await LoadListAsync(reload: true, cancellationToken).ConfigureAwait(true);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The page was left or access ended while the change ran, so there's nothing to show.
		}
		finally
		{
			Changing = false;
		}
	}

	/// <summary>
	///   Creates the Role named <see cref="NewRoleName" />, with <see cref="NewRoleDescription" />, one creation at a
	///   time and never while a Role change runs. A success empties both and loads the list again, so the Role shows as
	///   a button in every User's row, or keeps the list with <see cref="CreateReloadFailed" /> if that load fails; a
	///   failure keeps the list and what was typed, and sets <see cref="CreateError" />.
	/// </summary>
	/// <param name="cancellationToken">The page's token, cancelled when the page is left or access is lost.</param>
	/// <returns>A task that completes once the creation and the load after it finished, or the page stopped
	///   waiting.</returns>
	public async Task CreateRoleAsync(CancellationToken cancellationToken)
	{
		if (AccessLost || Creating || Changing)
		{
			return;
		}

		Creating = true;
		CreateError = null;
		CreateReloadFailed = false;
		try
		{
			Result<RoleSummary> result = await createRole
				.HandleAsync(new CreateRoleCommand(NewRoleName, NewRoleDescription), _admin, cancellationToken)
				.ConfigureAwait(true);
			// The page was left or access ended while the creation ran, and the handler finished anyway.
			if (AccessLost || cancellationToken.IsCancellationRequested)
			{
				return;
			}

			if (result.Failure)
			{
				string code = result.Error?.Code ?? string.Empty;
				CreateError = new ResultError(code, CreateMessageFor(code));

				return;
			}

			NewRoleName = string.Empty;
			NewRoleDescription = string.Empty;
			CreateReloadFailed = !await LoadListAsync(reload: true, cancellationToken).ConfigureAwait(true);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The page was left or access ended while the creation ran, so there's nothing to show.
		}
		finally
		{
			Creating = false;
		}
	}

	/// <summary>
	///   Takes the circuit's new authentication state. Once its User isn't a signed-in Admin, the Users are dropped for
	///   <see cref="AdminAccessLostMessage" /> and stay dropped: the router checked the Admin policy only when the page
	///   opened.
	/// </summary>
	/// <param name="principal">The circuit's User now.</param>
	/// <returns><see langword="true" /> when access is lost, so the page cancels what it's waiting on.</returns>
	public bool AccessChanged(ClaimsPrincipal principal)
	{
		ArgumentNullException.ThrowIfNull(principal);
		if (AccessLost)
		{
			return true;
		}

		_admin = principal;
		if (principal.Identity?.IsAuthenticated == true && principal.IsInRole(ApplicationConstants.AdminRole))
		{
			return false;
		}

		AccessLost = true;
		Users = null;
		ErrorMessage = AdminAccessLostMessage;

		return true;
	}

	private static ChangeRoleCommand CommandFor(UserWithRoles user, RoleSummary role)
	{
		return new ChangeRoleCommand(user.Id, role.Id, Holds(user, role) ? RoleChange.Remove : RoleChange.Assign);
	}

	// A reload after a Role change or creation keeps the list it already shows when it fails, and returns false so its
	// caller can say so; only the first load's failure replaces the list with the load error.
	private async Task<bool> LoadListAsync(bool reload, CancellationToken cancellationToken)
	{
		Result<UsersAndRoles> result;
		try
		{
			result = await getUsers.HandleAsync(new GetUsersQuery(), cancellationToken).ConfigureAwait(true);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			// The page was left or access ended, so there's nothing to show.
			return true;
		}

		// Access ended while the Users loaded, which is shared with other Admins and so runs to the end.
		if (AccessLost)
		{
			return true;
		}

		if (result.Failure)
		{
			if (reload)
			{
				return false;
			}

			ErrorMessage = MessageFor(result.Error?.Code);

			return true;
		}

		Users = result.Value?.Users ?? [];
		Roles = result.Value?.Roles ?? [];

		return true;
	}

	// The allow-list for a load (ADR-0001): Auth0's own error text went to the log already; the page shows only a fixed
	// message chosen by the code.
	private static string MessageFor(string? code) => code switch
	{
		ManagementApiErrors.RateLimited => ManagementApiErrors.RateLimitedMessage,
		ManagementApiErrors.Forbidden => ManagementApiErrors.ForbiddenMessage,
		ManagementApiErrors.Unavailable => ManagementApiErrors.UnavailableMessage,
		ManagementApiErrors.RoleNotFound => ManagementApiErrors.RoleNotFoundMessage,
		_ => GenericFailureMessage,
	};

	// The allow-list for a Role change (ADR-0001), as for a load: never the failure's own text.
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

	// The allow-list for a Role creation (ADR-0001), as for a load: never the failure's own text.
	private static string CreateMessageFor(string code) => code switch
	{
		CreateRoleErrors.NameRequired => CreateRoleErrors.NameRequiredMessage,
		CreateRoleErrors.NameTooLong => CreateRoleErrors.NameTooLongMessage,
		CreateRoleErrors.DescriptionTooLong => CreateRoleErrors.DescriptionTooLongMessage,
		ManagementApiErrors.RoleAlreadyExists => ManagementApiErrors.RoleAlreadyExistsMessage,
		ManagementApiErrors.RateLimited => ManagementApiErrors.RateLimitedMessage,
		ManagementApiErrors.Forbidden => ManagementApiErrors.ForbiddenMessage,
		ManagementApiErrors.Unavailable => ManagementApiErrors.UnavailableMessage,
		RoleChangeErrors.AdminRequired => RoleChangeErrors.AdminRequiredMessage,
		_ => GenericCreateFailureMessage,
	};
}
