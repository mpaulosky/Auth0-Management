// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     Auth0ManagementApi.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI
// =============================================

using Auth0.ManagementApi;
using Auth0.ManagementApi.Core;
using Auth0.ManagementApi.Roles;
using Auth0.ManagementApi.Users;

using Domain.Abstractions;

using Microsoft.Extensions.Options;

using AuthenticationApiException = Auth0.Core.Exceptions.ApiException;

namespace UI.Components.Features.Users;

/// <summary>
///   The <see cref="IManagementApi" /> over Auth0's <c>Auth0.ManagementApi</c> SDK, called with the Machine to Machine
///   application's client-credentials token.
/// </summary>
public sealed partial class Auth0ManagementApi : IManagementApi, IDisposable
{
	/// <summary>
	///   The name of the <see cref="HttpClient" /> both the token request and the Management API calls use.
	/// </summary>
	public const string HttpClientName = "Auth0ManagementApi";

	// The largest pages Auth0 serves for each list, so a long list takes as few calls as it can.
	private const int UsersPerPage = 100;
	private const int RolesPerPage = 100;
	private const int MembersPerPage = 100;
	private const int UserRolesPerPage = 100;

	// Auth0 serves only the first 1,000 Users of the list and answers 400 (invalid_paging) for a page that starts past
	// them. The lists stop at a page shorter than the page size, which is the last; ten full pages of Users reach the
	// limit, so the Users list also stops after the tenth rather than ask for one Auth0 would refuse.
	private const int UsersListLimit = 1000;
	private const int MaxUserPages = UsersListLimit / UsersPerPage;

	// Observed against the real Tenant, POST and DELETE /api/v2/users/{id}/roles answer a missing User with a 404,
	// errorCode inexistent_user and "The user does not exist.", and a missing Role with a 404, no errorCode and
	// "The role does not exist.". So only this errorCode maps to User.NotFound, and any other 404 to Role.NotFound.
	private const string UserNotFoundErrorCode = "inexistent_user";

	// What a failure log that leaves out Auth0's text shows when Auth0's answer had no errorCode.
	private const string NoErrorCode = "none";

	private readonly IHttpClientFactory _httpClientFactory;
	private readonly ILogger<Auth0ManagementApi> _logger;
	private readonly string _domain;
	private readonly ClientCredentialsTokenProvider _tokenProvider;

	/// <summary>
	///   Initializes a new instance of the <see cref="Auth0ManagementApi" /> class.
	/// </summary>
	/// <param name="httpClientFactory">Creates the HTTP clients for the token request and the Management API.</param>
	/// <param name="options">The Machine to Machine application's settings.</param>
	/// <param name="logger">
	///   Logs failures, with Auth0's own error text, except for a Profile Fields update, whose failure logs only the
	///   status and Auth0's error code.
	/// </param>
	public Auth0ManagementApi(IHttpClientFactory httpClientFactory, IOptions<ManagementApiOptions> options,
		ILogger<Auth0ManagementApi> logger)
	{
		ArgumentNullException.ThrowIfNull(httpClientFactory);
		ArgumentNullException.ThrowIfNull(options);

		ManagementApiOptions settings = options.Value;
		_httpClientFactory = httpClientFactory;
		_logger = logger;
		_domain = settings.Domain;

		// Created once: it holds the token and fetches a new one only when this one nears expiry. The HttpClient it's
		// given isn't disposed by it; HttpClients from the factory don't need disposing.
		_tokenProvider = new ClientCredentialsTokenProvider(settings.Domain, settings.ClientId, settings.ClientSecret,
			string.IsNullOrWhiteSpace(settings.Audience) ? null : settings.Audience,
			httpClientFactory.CreateClient(HttpClientName));
	}

	/// <inheritdoc />
	public Task<Result<IReadOnlyList<UserSummary>>> ListUsersAsync(CancellationToken cancellationToken)
	{
		return CallAsync<IReadOnlyList<UserSummary>>(nameof(ListUsersAsync), notFoundCode: null, async client =>
		{
			Pager<UserResponseSchema> pager = await client.Users.ListAsync(
				new ListUsersRequestParameters { PerPage = UsersPerPage, IncludeTotals = true },
				cancellationToken: cancellationToken).ConfigureAwait(false);
			List<UserSummary> users = [];
			int pages = 0;
			await foreach (Page<UserResponseSchema> page in pager.AsPagesAsync(cancellationToken).ConfigureAwait(false))
			{
				users.AddRange(page.Items.Select(user => new UserSummary(user.UserId ?? string.Empty, user.Name, user.Email)));
				if (++pages == MaxUserPages || page.Items.Count < UsersPerPage)
				{
					break;
				}
			}

			return users;
		}, cancellationToken);
	}

	/// <inheritdoc />
	public Task<Result<IReadOnlyList<RoleSummary>>> ListRolesAsync(CancellationToken cancellationToken)
	{
		return CallAsync<IReadOnlyList<RoleSummary>>(nameof(ListRolesAsync), notFoundCode: null, async client =>
		{
			Pager<Role> pager = await client.Roles.ListAsync(
				new ListRolesRequestParameters { PerPage = RolesPerPage, IncludeTotals = true },
				cancellationToken: cancellationToken).ConfigureAwait(false);
			List<RoleSummary> roles = [];
			await foreach (Page<Role> page in pager.AsPagesAsync(cancellationToken).ConfigureAwait(false))
			{
				roles.AddRange(page.Items.Select(role => new RoleSummary(role.Id ?? string.Empty, role.Name ?? string.Empty)));
				if (page.Items.Count < RolesPerPage)
				{
					break;
				}
			}

			return roles;
		}, cancellationToken);
	}

	/// <inheritdoc />
	public Task<Result<IReadOnlyList<UserSummary>>> ListRoleMembersAsync(string roleId,
		CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(roleId);

		return CallAsync<IReadOnlyList<UserSummary>>(nameof(ListRoleMembersAsync), RoleNotFoundCode, async client =>
		{
			// With take and no from, Auth0 pages the Role's Users by checkpoint, which has no limit on how far it reads.
			Pager<RoleUser> pager = await client.Roles.Users.ListAsync(roleId,
				new ListRoleUsersRequestParameters { Take = MembersPerPage },
				cancellationToken: cancellationToken).ConfigureAwait(false);
			List<UserSummary> members = [];
			await foreach (RoleUser member in pager.WithCancellation(cancellationToken).ConfigureAwait(false))
			{
				members.Add(new UserSummary(member.UserId ?? string.Empty, member.Name, member.Email));
			}

			return members;
		}, cancellationToken);
	}

	/// <inheritdoc />
	public Task<Result<IReadOnlyList<RoleSummary>>> ListUserRolesAsync(string userId,
		CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(userId);

		return CallAsync<IReadOnlyList<RoleSummary>>(nameof(ListUserRolesAsync), UserNotFoundCode, async client =>
		{
			Pager<Role> pager = await client.Users.Roles.ListAsync(userId,
				new ListUserRolesRequestParameters { PerPage = UserRolesPerPage, IncludeTotals = true },
				cancellationToken: cancellationToken).ConfigureAwait(false);
			List<RoleSummary> roles = [];
			await foreach (Page<Role> page in pager.AsPagesAsync(cancellationToken).ConfigureAwait(false))
			{
				roles.AddRange(page.Items.Select(role => new RoleSummary(role.Id ?? string.Empty, role.Name ?? string.Empty)));
				if (page.Items.Count < UserRolesPerPage)
				{
					break;
				}
			}

			return roles;
		}, cancellationToken);
	}

	/// <inheritdoc />
	public Task<Result> AssignRoleAsync(string userId, string roleId, CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(userId);
		ArgumentException.ThrowIfNullOrWhiteSpace(roleId);

		return ChangeAsync(nameof(AssignRoleAsync), client => client.Users.Roles.AssignAsync(userId,
			new AssignUserRolesRequestContent { Roles = [roleId] }, cancellationToken: cancellationToken),
			cancellationToken);
	}

	/// <inheritdoc />
	public Task<Result> RemoveRoleAsync(string userId, string roleId, CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(userId);
		ArgumentException.ThrowIfNullOrWhiteSpace(roleId);

		return ChangeAsync(nameof(RemoveRoleAsync), client => client.Users.Roles.DeleteAsync(userId,
			new DeleteUserRolesRequestContent { Roles = [roleId] }, cancellationToken: cancellationToken),
			cancellationToken);
	}

	/// <inheritdoc />
	public Task<Result<RoleSummary>> CreateRoleAsync(string name, string? description,
		CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(name);

		return CallAsync(nameof(CreateRoleAsync), notFoundCode: null, async client =>
		{
			CreateRoleResponseContent created = await client.Roles.CreateAsync(
				new CreateRoleRequestContent { Name = name, Description = description },
				cancellationToken: cancellationToken).ConfigureAwait(false);

			// What Auth0 created, not what was asked for: the identifier is only Auth0's to give.
			return new RoleSummary(created.Id ?? string.Empty, created.Name ?? string.Empty);
		}, cancellationToken, conflictCode: ManagementApiErrors.RoleAlreadyExists);
	}

	/// <inheritdoc />
	public Task<Result<ProfileFields>> GetProfileFieldsAsync(string userId, CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(userId);

		return CallAsync(nameof(GetProfileFieldsAsync), UserNotFoundCode, async client =>
		{
			GetUserResponseContent user = await client.Users.GetAsync(userId, new GetUserRequestParameters(),
				cancellationToken: cancellationToken).ConfigureAwait(false);

			return new ProfileFields(user.Name, user.GivenName, user.FamilyName, user.Nickname, user.Picture, user.Email);
		}, cancellationToken);
	}

	/// <inheritdoc />
	public Task<Result> UpdateProfileFieldsAsync(string userId, ProfileFields fields,
		CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(userId);
		ArgumentNullException.ThrowIfNull(fields);

		// Only these six properties are ever set, so nothing else about the User can change. A field that isn't set
		// stays undefined, which the SDK leaves out of the body; a null there would clear the field in Auth0.
		UpdateUserRequestContent content = new()
		{
			Name = Sent(fields.Name),
			GivenName = Sent(fields.GivenName),
			FamilyName = Sent(fields.FamilyName),
			Nickname = Sent(fields.Nickname),
			Picture = Sent(fields.Picture),
			Email = Sent(fields.Email),
		};

		// The User is updated by their id alone, so any 404 is the User's. A 400 is read as Auth0 refusing to change the
		// profile, as it does for a social or enterprise User whose connection updates it at each sign-in. Auth0's answer
		// may quote the fields sent, so its failure log leaves Auth0's text out.
		return WriteAsync(nameof(UpdateProfileFieldsAsync), UserNotFoundCode, ManagementApiErrors.FieldNotEditable,
			async client => await client.Users.UpdateAsync(userId, content, cancellationToken: cancellationToken)
				.ConfigureAwait(false),
			cancellationToken, omitAuth0TextFromLog: true);
	}

	/// <inheritdoc />
	public void Dispose()
	{
		_tokenProvider.Dispose();
	}

	// Changes a User's Roles, sharing the lists' failure mapping. A 404 names the User when Auth0 says so, and the Role
	// otherwise.
	private Task<Result> ChangeAsync(string operation, Func<ManagementClient, Task> change,
		CancellationToken cancellationToken)
	{
		return WriteAsync(operation, RoleChangeNotFoundCode, badRequestCode: null, change, cancellationToken,
			omitAuth0TextFromLog: false);
	}

	private static Optional<string?> Sent(string? value)
	{
		return value is null ? Optional<string?>.Undefined : Optional<string?>.Of(value);
	}

	// Makes one change whose answer carries nothing the app reads, sharing the lists' failure mapping.
	private async Task<Result> WriteAsync(string operation, Func<string?, string> notFoundCode,
		string? badRequestCode, Func<ManagementClient, Task> change, CancellationToken cancellationToken,
		bool omitAuth0TextFromLog = false)
	{
		Result<bool> result = await CallAsync(operation, notFoundCode, async client =>
		{
			await change(client).ConfigureAwait(false);
			return true;
		}, cancellationToken, badRequestCode: badRequestCode, omitAuth0TextFromLog: omitAuth0TextFromLog)
			.ConfigureAwait(false);

		// A failed Result always has an Error.
		return result.Failure ? Result.Fail(result.Error!.Code, result.Error.Message) : Result.Ok();
	}

	// The Users who hold a Role are listed by the Role's id alone, so any 404 is the Role's.
	private static string RoleNotFoundCode(string? _) => ManagementApiErrors.RoleNotFound;

	// A User's Roles are listed by the User's id alone, so any 404 is the User's.
	private static string UserNotFoundCode(string? _) => ManagementApiErrors.UserNotFound;

	private static string RoleChangeNotFoundCode(string? errorCode) =>
		string.Equals(errorCode, UserNotFoundErrorCode, StringComparison.Ordinal)
			? ManagementApiErrors.UserNotFound
			: ManagementApiErrors.RoleNotFound;

	// Runs one call and turns the failures the Management API is expected to have into a failed Result. Anything else is
	// a bug, and so is left to reach the global error handler. notFoundCode picks a 404's code from Auth0's errorCode;
	// without it, a 404 counts as the Management API being unavailable. conflictCode is a 409's code, for the one call
	// Auth0 answers that way, creating a Role whose name is taken; without it, a 409 counts as unavailable too.
	// badRequestCode is a 400's code, for the one call where a 400 has a meaning the Admin can act on, updating a
	// User's Profile Fields; without it, a 400 counts as unavailable, as for a list paged past Auth0's limit.
	// omitAuth0TextFromLog is for a call whose answer may quote what it sent about a User, updating their Profile Fields:
	// its failure log keeps only the status and Auth0's errorCode.
	private async Task<Result<T>> CallAsync<T>(string operation, Func<string?, string>? notFoundCode,
		Func<ManagementClient, Task<T>> call, CancellationToken cancellationToken, string? conflictCode = null,
		string? badRequestCode = null, bool omitAuth0TextFromLog = false)
	{
		// A client per call, on a fresh HttpClient from the factory, so the handlers rotate as the factory intends; the
		// token provider, which is what's worth keeping, is shared. The SDK's own retries are off: a retry on 429 or a
		// 5xx would hold the caller for seconds, and the caller can decide to try again.
		using ManagementClient client = new(new ManagementClientOptions
		{
			Domain = _domain,
			TokenProvider = _tokenProvider,
			HttpClient = _httpClientFactory.CreateClient(HttpClientName),
			MaxRetries = 0,
		});

		try
		{
			return Result.Ok(await call(client).ConfigureAwait(false));
		}
		catch (ManagementApiException exception)
		{
			if (omitAuth0TextFromLog)
			{
				// Auth0's message and body may quote the Profile Fields sent, and so may the exception's own text, so
				// neither is logged: only the status and Auth0's errorCode, which the SDK reads from the body.
				LogManagementApiFailureWithoutAuth0Text(operation, exception.StatusCode,
					exception.ErrorCode ?? NoErrorCode);
			}
			else
			{
				// Auth0's message, when the SDK parsed one from the body; otherwise the body itself, which for a status
				// the SDK has no type for is still Auth0's JSON.
				LogManagementApiFailure(exception, operation, exception.StatusCode,
					exception.Description ?? exception.Body?.ToString() ?? exception.Message);
			}

			return exception.StatusCode switch
			{
				// Each call that passes a not-found code passes one of ManagementApiErrors' codes; another is a bug here.
				404 when notFoundCode is not null => Fail<T>(notFoundCode(exception.ErrorCode)),
				409 when conflictCode is not null => Fail<T>(conflictCode),
				400 when badRequestCode is not null => Fail<T>(badRequestCode),
				429 => Fail<T>(ManagementApiErrors.RateLimited),
				403 => Fail<T>(ManagementApiErrors.Forbidden),
				_ => Unavailable<T>(),
			};
		}
		catch (AuthenticationApiException exception)
		{
			LogTokenFailure(exception, operation, exception.Message);
			return Unavailable<T>();
		}
		catch (HttpRequestException exception)
		{
			LogUnreachable(exception, operation);
			return Unavailable<T>();
		}
		catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
		{
			// The caller didn't cancel, so the SDK's timeout did. A cancellation the caller asked for propagates.
			LogUnreachable(exception, operation);
			return Unavailable<T>();
		}
	}

	private static Result<T> Unavailable<T>()
	{
		return Fail<T>(ManagementApiErrors.Unavailable);
	}

	private static Result<T> Fail<T>(string code)
	{
		ResultError error = ManagementApiErrors.For(code);
		return Result.Fail<T>(error.Code, error.Message);
	}

	[LoggerMessage(Level = LogLevel.Warning,
		Message = "The Management API call {Operation} failed with status {StatusCode}: {Auth0Error}")]
	private partial void LogManagementApiFailure(Exception exception, string operation, int statusCode,
		string auth0Error);

	[LoggerMessage(Level = LogLevel.Warning,
		Message = "The Management API call {Operation} failed with status {StatusCode} and error code {ErrorCode}")]
	private partial void LogManagementApiFailureWithoutAuth0Text(string operation, int statusCode, string errorCode);

	[LoggerMessage(Level = LogLevel.Warning,
		Message = "The Management API token request for {Operation} failed: {Auth0Error}")]
	private partial void LogTokenFailure(Exception exception, string operation, string auth0Error);

	[LoggerMessage(Level = LogLevel.Warning,
		Message = "The Management API couldn't be reached for {Operation}")]
	private partial void LogUnreachable(Exception exception, string operation);
}
