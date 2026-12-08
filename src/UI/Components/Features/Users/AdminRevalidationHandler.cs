// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminRevalidationHandler.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI
// =============================================

using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

namespace UI.Components.Features.Users;

/// <summary>
///   Decides whether a signed-in User may keep the authentication state they have, for an open circuit's User and for
///   a request's cookie session alike: an Admin keeps it only while their Roles in the Tenant include the Admin Role.
/// </summary>
/// <remarks>
///   <para>
///     Each check reads the User's own Roles in one Management API call (more only when they hold 100 or more Roles),
///     rather than listing the Tenant's Roles to find the Admin Role and then its members, so every open circuit and
///     every cookie session spends as few calls as it can. The call needs the <c>read:users</c>, <c>read:roles</c> and
///     <c>read:role_members</c> scopes, which the app already has. It caches nothing, so a renamed or recreated Admin
///     Role is seen at the next check. A User deleted from the Tenant, which the call answers with
///     <c>User.NotFound</c>, loses access as one without the Admin Role does, and nothing is logged, since that's a
///     removal rather than a failure.
///   </para>
///   <para>
///     A <c>ManagementApi.Forbidden</c> answer, which means the Machine to Machine application lost one of those
///     scopes, removes the Admin's access and logs an Error, so losing a scope doesn't quietly turn the check off.
///     Every other failed call, including a token request that fails (a refused or outdated client secret, say) and
///     comes back as <c>ManagementApi.Unavailable</c>, keeps the access until the next check and logs only a Warning.
///   </para>
/// </remarks>
public sealed partial class AdminRevalidationHandler
{
	private readonly IManagementApi _managementApi;
	private readonly ILogger<AdminRevalidationHandler> _logger;

	/// <summary>
	///   Creates the handler.
	/// </summary>
	/// <param name="managementApi">The Management API boundary.</param>
	/// <param name="logger">Logs a Management API call that failed.</param>
	public AdminRevalidationHandler(IManagementApi managementApi, ILogger<AdminRevalidationHandler> logger)
	{
		_managementApi = managementApi;
		_logger = logger;
	}

	/// <summary>
	///   Checks whether the User's authentication state is still valid.
	/// </summary>
	/// <param name="user">
	///   The circuit's User, or a request's cookie principal once its Auth0 role claim is mapped onto Roles.
	/// </param>
	/// <param name="cancellationToken">Cancels the Management API call; a cancellation propagates.</param>
	/// <returns>
	///   <see langword="true" /> for a Visitor, a User without the Admin Role, an Admin whose Roles in the Tenant
	///   include the Admin Role, or when the Management API call failed with any code but
	///   <see cref="ManagementApiErrors.Forbidden" /> or <see cref="ManagementApiErrors.UserNotFound" />, which keeps
	///   the state until the next check.
	///   <see langword="false" /> for an Admin with no identifier or a blank one, one whose Roles in the Tenant no
	///   longer include the Admin Role, a User the Tenant no longer has, or when the Management API call failed with
	///   <see cref="ManagementApiErrors.Forbidden" />.
	/// </returns>
	public async Task<bool> IsStillValidAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(user);

		if (user.Identity?.IsAuthenticated != true || !user.IsInRole(ApplicationConstants.AdminRole))
		{
			return true;
		}

		string? userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
		if (string.IsNullOrWhiteSpace(userId))
		{
			return false;
		}

		Result<IReadOnlyList<RoleSummary>> roles =
			await _managementApi.ListUserRolesAsync(userId, cancellationToken).ConfigureAwait(false);
		if (roles.Failure)
		{
			return HandleFailure(roles);
		}

		return (roles.Value ?? []).Any(role =>
			string.Equals(role.Name, ApplicationConstants.AdminRole, StringComparison.Ordinal));
	}

	private bool HandleFailure(Result failed)
	{
		// Only called for a failed Result, and a failed Result always has an Error.
		string code = failed.Error!.Code;
		if (string.Equals(code, ManagementApiErrors.UserNotFound, StringComparison.Ordinal))
		{
			// The User was deleted from the Tenant: a removal, not a failure, so nothing is logged.
			return false;
		}

		if (string.Equals(code, ManagementApiErrors.Forbidden, StringComparison.Ordinal))
		{
			LogRevalidationForbidden(code);

			return false;
		}

		LogRevalidationFailed(code);

		return true;
	}

	[LoggerMessage(Level = LogLevel.Error,
		Message = "Revalidating an Admin's access failed with {ErrorCode}; their access is removed because the Machine " +
			"to Machine application isn't allowed the call")]
	private partial void LogRevalidationForbidden(string errorCode);

	[LoggerMessage(Level = LogLevel.Warning,
		Message = "Revalidating an Admin's access failed with {ErrorCode}; their access stays until the next check")]
	private partial void LogRevalidationFailed(string errorCode);
}
