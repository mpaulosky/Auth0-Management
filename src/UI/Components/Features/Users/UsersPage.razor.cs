// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     UsersPage.razor.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

using Domain.Abstractions;

namespace UI.Components.Features.Users;

/// <summary>
///   The Users page: every User of the Tenant with their Roles, for an Admin.
/// </summary>
public sealed partial class UsersPage
{
	private const string GenericFailureMessage = "The Users couldn't be loaded. Try again later.";

	private const string NotSet = "Not set";

	private readonly CancellationTokenSource _loading = new();

	private IReadOnlyList<UserWithRoles>? _users;

	private string? _errorMessage;

	/// <inheritdoc />
	public void Dispose()
	{
		_loading.Cancel();
		_loading.Dispose();
	}

	/// <inheritdoc />
	protected override async Task OnInitializedAsync()
	{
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

		if (result.Failure)
		{
			_errorMessage = MessageFor(result.Error?.Code);

			return;
		}

		_users = result.Value ?? [];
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
