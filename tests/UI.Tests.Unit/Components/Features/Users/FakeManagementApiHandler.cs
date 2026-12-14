// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     FakeManagementApiHandler.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Web;

namespace UI.Tests.Unit.Components.Features.Users;

/// <summary>
///   Stands in for Auth0: the token endpoint (<c>/oauth/token</c>) and the Management API's Users, Roles, Role members
///   and User's Roles lists, served a page at a time, the assigning and removing of a User's Roles, the creating of
///   a Role, and the reading and updating of one User, or a failure when one is set.
/// </summary>
internal sealed class FakeManagementApiHandler : HttpMessageHandler
{
	/// <summary>The distinctive access token the fake token endpoint hands out.</summary>
	public const string AccessToken = "placeholder-access-token-5e1d7c";

	/// <summary>
	///   The <c>errorCode</c> Auth0 answers a 404 with when the User doesn't exist, as observed against the real Tenant.
	///   A missing Role comes back as a 404 with no <c>errorCode</c>.
	/// </summary>
	public const string UserNotFoundErrorCode = "inexistent_user";

	/// <summary>The identifier the fake Management API gives every Role it creates.</summary>
	public const string CreatedRoleId = "rol_new";

	private readonly ConcurrentQueue<string> _tokenRequestBodies = new();
	private readonly ConcurrentQueue<HttpRequestMessage> _apiRequests = new();
	private readonly ConcurrentQueue<FakeRoleChange> _roleChanges = new();
	private readonly ConcurrentQueue<string> _roleCreations = new();
	private readonly ConcurrentQueue<FakeUserUpdate> _userUpdates = new();

	/// <summary>
	///   Auth0 serves only the first 1,000 Users of the list: a page that starts at record 1,000 or later answers 400
	///   (<c>invalid_paging</c>).
	/// </summary>
	public const int UsersListLimit = 1000;

	/// <summary>
	///   The Users, one list per page; the page after the last is empty, as Auth0's is, unless it starts past
	///   <see cref="UsersListLimit" />.
	/// </summary>
	public IReadOnlyList<IReadOnlyList<FakeUser>> UserPages { get; init; } = [];

	/// <summary>The Roles, one list per page.</summary>
	public IReadOnlyList<IReadOnlyList<FakeRole>> RolePages { get; init; } = [];

	/// <summary>The User's own Roles, one list per page, served for any User's identifier.</summary>
	public IReadOnlyList<IReadOnlyList<FakeRole>> UserRolePages { get; init; } = [];

	/// <summary>The Role's members, one list per page, linked by a checkpoint cursor.</summary>
	public IReadOnlyList<IReadOnlyList<FakeUser>> MemberPages { get; init; } = [];

	/// <summary>The Users served one at a time, each from <c>/api/v2/users/{its id}</c>.</summary>
	public IReadOnlyList<FakeUserProfile> UserProfiles { get; init; } = [];

	/// <summary>When set, the token endpoint answers with this status and <see cref="FailureBody" />.</summary>
	public HttpStatusCode? TokenFailure { get; set; }

	/// <summary>When set, every Management API call answers with this status and <see cref="FailureBody" />.</summary>
	public HttpStatusCode? ApiFailure { get; set; }

	/// <summary>When set, every Management API call throws an <see cref="HttpRequestException" />.</summary>
	public bool ThrowOnApiCall { get; set; }

	/// <summary>
	///   When set, every Management API call throws a <see cref="TaskCanceledException" />, as an HTTP timeout does,
	///   while the caller's token isn't cancelled.
	/// </summary>
	public bool TimeOutOnApiCall { get; set; }

	/// <summary>The body of a failed response.</summary>
	public string FailureBody { get; set; } = "{}";

	/// <summary>The form bodies of the requests to the token endpoint.</summary>
	public IReadOnlyCollection<string> TokenRequestBodies => _tokenRequestBodies;

	/// <summary>The requests to the Management API.</summary>
	public IReadOnlyCollection<HttpRequestMessage> ApiRequests => _apiRequests;

	/// <summary>Each request that assigned or removed a User's Roles, with its JSON body.</summary>
	public IReadOnlyCollection<FakeRoleChange> RoleChanges => _roleChanges;

	/// <summary>The JSON body of each request that created a Role.</summary>
	public IReadOnlyCollection<string> RoleCreations => _roleCreations;

	/// <summary>
	///   Each request to <c>/api/v2/users/{id}</c> that wasn't a <c>GET</c>, with its method and JSON body.
	/// </summary>
	public IReadOnlyCollection<FakeUserUpdate> UserUpdates => _userUpdates;

	/// <summary>The audience each token request asked for.</summary>
	public IEnumerable<string?> RequestedAudiences =>
		_tokenRequestBodies.Select(body => HttpUtility.ParseQueryString(body)["audience"]);

	protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
		CancellationToken cancellationToken)
	{
		string path = request.RequestUri?.AbsolutePath ?? string.Empty;
		if (path == "/oauth/token")
		{
			string body = request.Content is null
				? string.Empty
				: await request.Content.ReadAsStringAsync(cancellationToken);
			_tokenRequestBodies.Enqueue(body);

			return TokenFailure is { } tokenFailure
				? Json(tokenFailure, FailureBody)
				: Json(HttpStatusCode.OK, JsonSerializer.Serialize(new Dictionary<string, object>
				{
					["access_token"] = AccessToken,
					["token_type"] = "Bearer",
					["expires_in"] = 86400,
				}));
		}

		_apiRequests.Enqueue(request);
		if (ThrowOnApiCall)
		{
			throw new HttpRequestException("The fake network is down.");
		}

		if (TimeOutOnApiCall)
		{
			throw new TaskCanceledException("The fake request timed out.");
		}

		if (ApiFailure is { } apiFailure)
		{
			return Json(apiFailure, FailureBody);
		}

		if ((request.Method == HttpMethod.Post || request.Method == HttpMethod.Delete) &&
			path.StartsWith("/api/v2/users/", StringComparison.Ordinal) && path.EndsWith("/roles", StringComparison.Ordinal))
		{
			// Read now: the content is disposed once the response is back.
			string body = request.Content is null
				? string.Empty
				: await request.Content.ReadAsStringAsync(cancellationToken);
			_roleChanges.Enqueue(new FakeRoleChange(request.Method, path, body));

			// Auth0 answers both with no content.
			return new HttpResponseMessage(HttpStatusCode.NoContent);
		}

		if (request.Method == HttpMethod.Post && path == "/api/v2/roles")
		{
			// Read now: the content is disposed once the response is back.
			string body = request.Content is null
				? string.Empty
				: await request.Content.ReadAsStringAsync(cancellationToken);
			_roleCreations.Enqueue(body);

			// Auth0 answers with the Role it created: its own id, and the name it was sent.
			using JsonDocument sent = JsonDocument.Parse(body);
			return Json(HttpStatusCode.OK, JsonSerializer.Serialize(new Dictionary<string, string?>
			{
				["id"] = CreatedRoleId,
				["name"] = sent.RootElement.GetProperty("name").GetString(),
			}));
		}

		if (path.StartsWith("/api/v2/users/", StringComparison.Ordinal) &&
			!path["/api/v2/users/".Length..].Contains('/', StringComparison.Ordinal))
		{
			string userId = Uri.UnescapeDataString(path["/api/v2/users/".Length..]);
			if (request.Method != HttpMethod.Get)
			{
				// Read now: the content is disposed once the response is back.
				string body = request.Content is null
					? string.Empty
					: await request.Content.ReadAsStringAsync(cancellationToken);
				_userUpdates.Enqueue(new FakeUserUpdate(request.Method, path, body));

				// Auth0 answers with the User as it now is; the adapter reads none of it.
				return Json(HttpStatusCode.OK, JsonSerializer.Serialize(new Dictionary<string, string?>
				{
					["user_id"] = userId,
				}));
			}

			FakeUserProfile? profile = UserProfiles.FirstOrDefault(user => user.Id == userId);

			return profile is null
				? Json(HttpStatusCode.NotFound, JsonSerializer.Serialize(new Dictionary<string, object>
				{
					["statusCode"] = 404,
					["error"] = "Not Found",
					["message"] = "The user does not exist.",
					["errorCode"] = UserNotFoundErrorCode,
				}))
				: Json(HttpStatusCode.OK, JsonSerializer.Serialize(new Dictionary<string, string?>
				{
					["user_id"] = profile.Id,
					["name"] = profile.Name,
					["given_name"] = profile.GivenName,
					["family_name"] = profile.FamilyName,
					["nickname"] = profile.Nickname,
					["picture"] = profile.Picture,
					["email"] = profile.Email,
				}));
		}

		System.Collections.Specialized.NameValueCollection query = HttpUtility.ParseQueryString(request.RequestUri?.Query ?? string.Empty);
		if (path == "/api/v2/users")
		{
			int pageIndex = query["page"] is { } pageText ? int.Parse(pageText, System.Globalization.CultureInfo.InvariantCulture) : 0;
			int perPage = query["per_page"] is { } perPageText ? int.Parse(perPageText, System.Globalization.CultureInfo.InvariantCulture) : 50;
			if (pageIndex * perPage >= UsersListLimit)
			{
				return Json(HttpStatusCode.BadRequest,
					"""{"statusCode":400,"error":"Bad Request","message":"You can only page through the first 1000 records.","errorCode":"invalid_paging"}""");
			}

			IReadOnlyList<FakeUser> page = PageAt(UserPages, query["page"]);
			return Json(HttpStatusCode.OK, JsonSerializer.Serialize(new Dictionary<string, object>
			{
				["start"] = 0,
				["limit"] = 50,
				["length"] = page.Count,
				["total"] = UserPages.Sum(users => users.Count),
				["users"] = page.Select(ToJson).ToList(),
			}));
		}

		if (path == "/api/v2/roles")
		{
			return RolesPage(RolePages, query["page"]);
		}

		if (path.StartsWith("/api/v2/users/", StringComparison.Ordinal) && path.EndsWith("/roles", StringComparison.Ordinal))
		{
			return RolesPage(UserRolePages, query["page"]);
		}

		if (path.StartsWith("/api/v2/roles/", StringComparison.Ordinal) && path.EndsWith("/users", StringComparison.Ordinal))
		{
			// The cursor is "page-<n>"; the first request has none.
			string? from = query["from"];
			int index = from is null ? 0 : int.Parse(from["page-".Length..], System.Globalization.CultureInfo.InvariantCulture);
			IReadOnlyList<FakeUser> page = index < MemberPages.Count ? MemberPages[index] : [];
			Dictionary<string, object> content = new() { ["users"] = page.Select(ToJson).ToList() };
			if (index + 1 < MemberPages.Count)
			{
				content["next"] = $"page-{index + 1}";
			}

			return Json(HttpStatusCode.OK, JsonSerializer.Serialize(content));
		}

		return Json(HttpStatusCode.NotFound, """{"statusCode":404,"error":"Not Found","message":"No such route."}""");
	}

	private static HttpResponseMessage RolesPage(IReadOnlyList<IReadOnlyList<FakeRole>> pages, string? pageText)
	{
		IReadOnlyList<FakeRole> page = PageAt(pages, pageText);
		return Json(HttpStatusCode.OK, JsonSerializer.Serialize(new Dictionary<string, object>
		{
			["start"] = 0,
			["limit"] = 50,
			["total"] = pages.Sum(roles => roles.Count),
			["roles"] = page.Select(role => new Dictionary<string, string> { ["id"] = role.Id, ["name"] = role.Name })
				.ToList(),
		}));
	}

	private static IReadOnlyList<T> PageAt<T>(IReadOnlyList<IReadOnlyList<T>> pages, string? page)
	{
		int index = page is null ? 0 : int.Parse(page, System.Globalization.CultureInfo.InvariantCulture);
		return index < pages.Count ? pages[index] : [];
	}

	private static Dictionary<string, string?> ToJson(FakeUser user) => new()
	{
		["user_id"] = user.Id,
		["name"] = user.Name,
		["email"] = user.Email,
	};

	private static HttpResponseMessage Json(HttpStatusCode status, string body) => new(status)
	{
		Content = new StringContent(body, Encoding.UTF8, "application/json"),
	};
}

/// <summary>A User as the fake Management API serves it.</summary>
internal sealed record FakeUser(string Id, string? Name, string? Email);

/// <summary>One User as the fake Management API serves them from <c>/api/v2/users/{id}</c>.</summary>
internal sealed record FakeUserProfile(string Id, string? Name, string? GivenName, string? FamilyName,
	string? Nickname, string? Picture, string? Email);

/// <summary>A request to <c>/api/v2/users/{id}</c> that wasn't a <c>GET</c>.</summary>
internal sealed record FakeUserUpdate(HttpMethod Method, string Path, string Body);

/// <summary>A request that assigned or removed a User's Roles.</summary>
internal sealed record FakeRoleChange(HttpMethod Method, string Path, string Body);

/// <summary>A Role as the fake Management API serves it.</summary>
internal sealed record FakeRole(string Id, string Name);
