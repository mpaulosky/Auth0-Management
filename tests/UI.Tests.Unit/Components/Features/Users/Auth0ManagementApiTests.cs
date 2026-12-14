// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     Auth0ManagementApiTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text.Json;
using System.Web;

using Domain.Abstractions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using UI.Components.Features.Users;

using TestContext = Xunit.TestContext;

namespace UI.Tests.Unit.Components.Features.Users;

// These drive the real Auth0ManagementApi, registered by AddUsersFeature, with a fake HttpMessageHandler behind both
// the token request and the Management API calls, so no test reaches Auth0.
public class Auth0ManagementApiTests
{
	private const string Domain = "management.placeholder.invalid";
	private const string ClientSecret = "placeholder-management-secret-9b2f4a";
	private const string RoleId = "rol_admins";
	private const string UserId = "auth0|ada";
	private const string Auth0ErrorText = "auth0-says-distinctive-error-text-3c8e";

	public static TheoryData<string, string, string> Failures => new()
	{
		{ "members", "404", "Role.NotFound" },
		{ "users", "429", "ManagementApi.RateLimited" },
		{ "roles", "429", "ManagementApi.RateLimited" },
		{ "members", "429", "ManagementApi.RateLimited" },
		{ "users", "403", "ManagementApi.Forbidden" },
		{ "roles", "403", "ManagementApi.Forbidden" },
		{ "members", "403", "ManagementApi.Forbidden" },
		{ "users", "500", "ManagementApi.Unavailable" },
		{ "roles", "500", "ManagementApi.Unavailable" },
		{ "members", "500", "ManagementApi.Unavailable" },
		{ "users", "503", "ManagementApi.Unavailable" },
		{ "roles", "503", "ManagementApi.Unavailable" },
		{ "members", "503", "ManagementApi.Unavailable" },
		{ "users", "token-401", "ManagementApi.Unavailable" },
		{ "roles", "token-401", "ManagementApi.Unavailable" },
		{ "members", "token-401", "ManagementApi.Unavailable" },
		{ "users", "network", "ManagementApi.Unavailable" },
		{ "roles", "network", "ManagementApi.Unavailable" },
		{ "members", "network", "ManagementApi.Unavailable" },
		{ "users", "timeout", "ManagementApi.Unavailable" },
		{ "roles", "timeout", "ManagementApi.Unavailable" },
		{ "members", "timeout", "ManagementApi.Unavailable" },
		{ "user-roles", "404", "User.NotFound" },
		{ "user-roles", "403", "ManagementApi.Forbidden" },
		{ "user-roles", "429", "ManagementApi.RateLimited" },
		{ "user-roles", "500", "ManagementApi.Unavailable" },
		{ "user-roles", "503", "ManagementApi.Unavailable" },
		{ "user-roles", "token-401", "ManagementApi.Unavailable" },
		{ "user-roles", "network", "ManagementApi.Unavailable" },
		{ "user-roles", "timeout", "ManagementApi.Unavailable" },
	};

	public static TheoryData<string, string, string> RoleChangeFailures
	{
		get
		{
			TheoryData<string, string, string> data = [];
			foreach (string call in new[] { "assign", "remove" })
			{
				data.Add(call, "404-user", ManagementApiErrors.UserNotFound);
				data.Add(call, "404-role", ManagementApiErrors.RoleNotFound);
				data.Add(call, "403", ManagementApiErrors.Forbidden);
				data.Add(call, "429", ManagementApiErrors.RateLimited);
				data.Add(call, "500", ManagementApiErrors.Unavailable);
				data.Add(call, "503", ManagementApiErrors.Unavailable);
				data.Add(call, "token-401", ManagementApiErrors.Unavailable);
				data.Add(call, "network", ManagementApiErrors.Unavailable);
				data.Add(call, "timeout", ManagementApiErrors.Unavailable);
			}

			return data;
		}
	}

	/// <summary>Which Profile Fields an update sends.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum SentFields
	{
		OnlyTheGivenName,
		AllSix,
	}

	/// <summary>One of the two calls on a User's Profile Fields.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum ProfileCall
	{
		Get,
		Update,
	}

	public static TheoryData<SentFields> ProfileUpdates => [SentFields.OnlyTheGivenName, SentFields.AllSix];

	public static TheoryData<ProfileCall, string, string, string> ProfileCallFailures
	{
		get
		{
			const string userNotFound = "The User wasn't found. They may have been deleted in Auth0.";
			const string unavailable = "Auth0 couldn't be reached. Try again later.";
			TheoryData<ProfileCall, string, string, string> cases = new()
			{
				{
					ProfileCall.Update, "400", "User.FieldNotEditable",
					"Auth0 won't change this User's profile, because their social or enterprise connection updates it at " +
					"each sign-in."
				},
				{ ProfileCall.Update, "404-user", "User.NotFound", userNotFound },
				{ ProfileCall.Update, "404-role", "User.NotFound", userNotFound },
				{ ProfileCall.Get, "404-user", "User.NotFound", userNotFound },
				{ ProfileCall.Get, "404-role", "User.NotFound", userNotFound },
				{ ProfileCall.Get, "400", "ManagementApi.Unavailable", unavailable },
			};
			foreach (ProfileCall call in (ProfileCall[])[ProfileCall.Get, ProfileCall.Update])
			{
				cases.Add(call, "429", "ManagementApi.RateLimited",
					"Auth0 is receiving too many requests. Wait a moment and try again.");
				cases.Add(call, "403", "ManagementApi.Forbidden",
					"The app isn't allowed to do that in Auth0. Check the Machine to Machine application's scopes.");
				cases.Add(call, "500", "ManagementApi.Unavailable", unavailable);
			}

			return cases;
		}
	}

	/// <summary>One of the two calls that change a User's Roles.</summary>
	[SuppressMessage(
		"Maintainability", "CA1515", Justification = "It types the public theory's parameter, so it must be public.")]
	public enum RoleChange
	{
		Assign,
		Remove,
	}

	// The status Auth0 answers a Profile Fields update with, and the errorCode its body carries. No 500: the SDK reads
	// errorCode from the body only for the statuses it has its own error type for, so a 500's log shows none. The 500
	// has its own test, UpdateProfileFieldsAsync_ManagementApiFailsWithUntypedStatus_LogsStatusButNotTheSentFields.
	public static TheoryData<int, string> ProfileUpdateFailures => new()
	{
		{ 400, "invalid_body" },
		{ 404, "inexistent_user" },
		{ 429, "too_many_requests" },
	};

	public static TheoryData<RoleChange, string> RoleChangeLoggedFailures => new()
	{
		{ RoleChange.Assign, "404-role" },
		{ RoleChange.Assign, "500" },
		{ RoleChange.Remove, "404-role" },
		{ RoleChange.Remove, "500" },
	};

	[Fact]
	public async Task ListUsersAsync_ManagementApiReturnsSeveralPages_ReturnsEveryUser()
	{
		// Arrange
		// A full first page, so the second is asked for, and a short second page, which is the last.
		List<FakeUser> firstPage = [.. Enumerable.Range(1, 100)
			.Select(number => new FakeUser($"auth0|{number}", $"User {number}", $"user{number}@example.com"))];
		List<FakeUser> secondPage =
		[
			new FakeUser("auth0|101", "Ada", "ada@example.com"),
			new FakeUser("auth0|102", "Bea", null),
			new FakeUser("auth0|103", null, "cy@example.com"),
		];
		using FakeManagementApiHandler handler = new() { UserPages = [firstPage, secondPage] };
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result<IReadOnlyList<UserSummary>> result = await api.ListUsersAsync(TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		result.Value.Should().Equal(
			firstPage.Concat(secondPage).Select(user => new UserSummary(user.Id, user.Name, user.Email)));
	}

	[Theory]
	[InlineData(0, 1)]
	[InlineData(1, 1)]
	[InlineData(150, 2)]
	[InlineData(200, 3)]
	[InlineData(1000, 10)]
	public async Task ListUsersAsync_PageShorterThanPageSize_RequestsNoFurtherPage(int userCount, int expectedRequests)
	{
		// Arrange
		List<FakeUser> users = [.. Enumerable.Range(1, userCount)
			.Select(number => new FakeUser($"auth0|{number}", $"User {number}", null))];
		using FakeManagementApiHandler handler = new() { UserPages = [.. users.Chunk(100)] };
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result<IReadOnlyList<UserSummary>> result = await api.ListUsersAsync(TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		result.Value.Should().Equal(users.Select(user => new UserSummary(user.Id, user.Name, user.Email)));
		handler.ApiRequests.Count(request => request.RequestUri!.AbsolutePath == "/api/v2/users")
			.Should().Be(expectedRequests);
	}

	[Theory]
	[InlineData(901)]
	[InlineData(950)]
	[InlineData(1000)]
	public async Task ListUsersAsync_MoreThan900Users_ReturnsThemWithoutPagingPastAuth0sLimit(int userCount)
	{
		// Arrange
		List<FakeUser> users = [.. Enumerable.Range(1, userCount)
			.Select(number => new FakeUser($"auth0|{number}", $"User {number}", null))];
		using FakeManagementApiHandler handler = new() { UserPages = [.. users.Chunk(100)] };
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result<IReadOnlyList<UserSummary>> result = await api.ListUsersAsync(TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		result.Value.Should().Equal(users.Select(user => new UserSummary(user.Id, user.Name, user.Email)));
	}

	[Fact]
	public async Task ListRolesAsync_ManagementApiReturnsSeveralPages_ReturnsEveryRole()
	{
		// Arrange
		// A full first page, so the second is asked for, and a short second page, which is the last.
		List<FakeRole> firstPage = [.. Enumerable.Range(1, 100).Select(number => new FakeRole($"rol_{number}", $"Role {number}"))];
		List<FakeRole> secondPage =
		[
			new FakeRole("rol_101", "Admin"),
			new FakeRole("rol_102", "Editor"),
			new FakeRole("rol_103", "Viewer"),
		];
		using FakeManagementApiHandler handler = new() { RolePages = [firstPage, secondPage] };
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result<IReadOnlyList<RoleSummary>> result = await api.ListRolesAsync(TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		result.Value.Should().Equal(firstPage.Concat(secondPage).Select(role => new RoleSummary(role.Id, role.Name)));
	}

	[Theory]
	[InlineData(0, 1)]
	[InlineData(1, 1)]
	[InlineData(150, 2)]
	[InlineData(200, 3)]
	public async Task ListRolesAsync_PageShorterThanPageSize_RequestsNoFurtherPage(int roleCount, int expectedRequests)
	{
		// Arrange
		List<FakeRole> roles = [.. Enumerable.Range(1, roleCount).Select(number => new FakeRole($"rol_{number}", $"Role {number}"))];
		using FakeManagementApiHandler handler = new() { RolePages = [.. roles.Chunk(100)] };
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result<IReadOnlyList<RoleSummary>> result = await api.ListRolesAsync(TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		result.Value.Should().Equal(roles.Select(role => new RoleSummary(role.Id, role.Name)));
		handler.ApiRequests.Count(request => request.RequestUri!.AbsolutePath == "/api/v2/roles")
			.Should().Be(expectedRequests);
	}

	[Fact]
	public async Task ListRoleMembersAsync_ManagementApiReturnsSeveralPages_ReturnsEveryMember()
	{
		// Arrange
		using FakeManagementApiHandler handler = new()
		{
			MemberPages =
			[
				[new FakeUser("auth0|1", "Ada", "ada@example.com")],
				[new FakeUser("auth0|2", "Bea", "bea@example.com")],
				[new FakeUser("auth0|3", "Cy", null)],
			],
		};
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result<IReadOnlyList<UserSummary>> result =
			await api.ListRoleMembersAsync(RoleId, TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		result.Value.Should().Equal(
			new UserSummary("auth0|1", "Ada", "ada@example.com"),
			new UserSummary("auth0|2", "Bea", "bea@example.com"),
			new UserSummary("auth0|3", "Cy", null));
		handler.ApiRequests.Should().HaveCount(3)
			.And.OnlyContain(request => request.RequestUri!.AbsolutePath == $"/api/v2/roles/{RoleId}/users");
	}

	[Theory]
	[InlineData(0, 1)]
	[InlineData(1, 1)]
	[InlineData(150, 2)]
	[InlineData(200, 3)]
	public async Task ListUserRolesAsync_RolesOverSeveralPages_ReturnsEveryRoleAndStopsAtShortPage(int roleCount,
		int expectedRequests)
	{
		// Arrange
		List<FakeRole> roles = [.. Enumerable.Range(1, roleCount).Select(number => new FakeRole($"rol_{number}", $"Role {number}"))];
		using FakeManagementApiHandler handler = new() { UserRolePages = [.. roles.Chunk(100)] };
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result<IReadOnlyList<RoleSummary>> result =
			await api.ListUserRolesAsync(UserId, TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		result.Value.Should().Equal(roles.Select(role => new RoleSummary(role.Id, role.Name)));
		handler.ApiRequests.Should().HaveCount(expectedRequests)
			.And.OnlyContain(request =>
				request.RequestUri!.AbsolutePath == $"/api/v2/users/{Uri.EscapeDataString(UserId)}/roles");
	}

	[Fact]
	public async Task ListUserRolesAsync_SeveralPages_RequestsEachPageWithPerPage100()
	{
		// Arrange
		List<FakeRole> roles = [.. Enumerable.Range(1, 150).Select(number => new FakeRole($"rol_{number}", $"Role {number}"))];
		using FakeManagementApiHandler handler = new() { UserRolePages = [.. roles.Chunk(100)] };
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result<IReadOnlyList<RoleSummary>> result =
			await api.ListUserRolesAsync(UserId, TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		// HttpClient sets RequestUri on every request it sends, so both RequestUri! below are never null.
		List<HttpRequestMessage> pageRequests = [.. handler.ApiRequests.Where(request =>
			request.RequestUri!.AbsolutePath == $"/api/v2/users/{Uri.EscapeDataString(UserId)}/roles")];
		pageRequests.Should().HaveCount(2)
			.And.OnlyContain(request => HttpUtility.ParseQueryString(request.RequestUri!.Query)["per_page"] == "100");
	}

	[Fact]
	public async Task Lists_SeveralCallsWithinTokenLifetime_RequestTokenOnce()
	{
		// Arrange
		using FakeManagementApiHandler handler = new()
		{
			UserPages = [[new FakeUser("auth0|1", "Ada", null)]],
			RolePages = [[new FakeRole("rol_1", "Admin")]],
			MemberPages = [[new FakeUser("auth0|1", "Ada", null)]],
		};
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		// Act
		await api.ListUsersAsync(cancellationToken);
		await api.ListRolesAsync(cancellationToken);
		await api.ListRoleMembersAsync(RoleId, cancellationToken);
		await api.ListUsersAsync(cancellationToken);

		// Assert
		handler.TokenRequestBodies.Should().ContainSingle();
		handler.ApiRequests.Should().NotBeEmpty()
			.And.OnlyContain(request =>
				request.Headers.Authorization != null &&
				request.Headers.Authorization.Scheme == "Bearer" &&
				request.Headers.Authorization.Parameter == FakeManagementApiHandler.AccessToken);
	}

	[Theory]
	[InlineData(null, "https://management.placeholder.invalid/api/v2/")]
	[InlineData("https://custom-audience.example/", "https://custom-audience.example/")]
	public async Task ListUsersAsync_AudienceSetting_RequestsTokenForConfiguredOrDefaultAudience(string? audience,
		string expected)
	{
		// Arrange
		using FakeManagementApiHandler handler = new();
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs, audience);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		await api.ListUsersAsync(TestContext.Current.CancellationToken);

		// Assert
		handler.RequestedAudiences.Should().Equal(expected);
	}

	[Theory]
	[MemberData(nameof(Failures))]
	public async Task Lists_ManagementApiFails_ReturnFailedResultWithStableCode(string list, string failure,
		string expectedCode)
	{
		// Arrange
		using FakeManagementApiHandler handler = new();
		Fail(handler, failure);
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result result = await ListAsync(api, list, TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error!.Code.Should().Be(expectedCode);
		result.Error.Message.Should().NotBeNullOrWhiteSpace();
	}

	[Theory]
	[InlineData("users", "403")]
	[InlineData("users", "429")]
	[InlineData("users", "500")]
	[InlineData("users", "503")]
	[InlineData("members", "404")]
	[InlineData("user-roles", "404")]
	public async Task Lists_ManagementApiFails_LogAuth0ErrorTextButKeepItOutOfTheMessage(string list, string failure)
	{
		// Arrange
		using FakeManagementApiHandler handler = new();
		Fail(handler, failure);
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result result = await ListAsync(api, list, TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error!.Message.Should().NotContain(Auth0ErrorText);
		logs.Messages.Should().Contain(message => message.Contains(Auth0ErrorText, StringComparison.Ordinal));
	}

	[Fact]
	public async Task Lists_SuccessAndFailure_NeverExposeClientSecretOrToken()
	{
		// Arrange
		using FakeManagementApiHandler handler = new()
		{
			UserPages = [[new FakeUser("auth0|1", "Ada", null)]],
			RolePages = [[new FakeRole("rol_1", "Admin")]],
			MemberPages = [[new FakeUser("auth0|1", "Ada", null)]],
		};
		using FakeManagementApiHandler tokenFailureHandler = new();
		Fail(tokenFailureHandler, "token-401");
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		using ServiceProvider tokenFailureProvider = ServicesWith(tokenFailureHandler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();
		IManagementApi tokenFailureApi = tokenFailureProvider.GetRequiredService<IManagementApi>();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		List<Result> results = [];

		// Act
		results.Add(await api.ListUsersAsync(cancellationToken));
		results.Add(await api.ListRolesAsync(cancellationToken));
		results.Add(await api.ListRoleMembersAsync(RoleId, cancellationToken));
		Fail(handler, "500");
		results.Add(await api.ListUsersAsync(cancellationToken));
		results.Add(await tokenFailureApi.ListUsersAsync(cancellationToken));

		// Assert
		results.Should().HaveCount(5);
		results.Where(result => result.Failure).Should().HaveCount(2);
		logs.Messages.Should().NotBeEmpty();
		List<string> exposedText = [.. logs.Messages, .. results.Select(result => result.Error?.Message ?? string.Empty)];
		exposedText.Should().NotContain(text => text.Contains(ClientSecret, StringComparison.Ordinal));
		exposedText.Should().NotContain(text => text.Contains(FakeManagementApiHandler.AccessToken, StringComparison.Ordinal));
	}

	[Fact]
	public async Task AssignRoleAsync_ManagementApiAccepts_PostsRoleToUsersRolesAndSucceeds()
	{
		// Arrange
		using FakeManagementApiHandler handler = new();
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result result = await api.AssignRoleAsync(UserId, RoleId, TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		FakeRoleChange change = handler.RoleChanges.Should().ContainSingle().Subject;
		change.Method.Should().Be(HttpMethod.Post);
		change.Path.Should().Be($"/api/v2/users/{Uri.EscapeDataString(UserId)}/roles");
		RolesIn(change.Body).Should().Equal(RoleId);
	}

	[Fact]
	public async Task RemoveRoleAsync_ManagementApiAccepts_DeletesRoleFromUsersRolesAndSucceeds()
	{
		// Arrange
		using FakeManagementApiHandler handler = new();
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result result = await api.RemoveRoleAsync(UserId, RoleId, TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		FakeRoleChange change = handler.RoleChanges.Should().ContainSingle().Subject;
		change.Method.Should().Be(HttpMethod.Delete);
		change.Path.Should().Be($"/api/v2/users/{Uri.EscapeDataString(UserId)}/roles");
		RolesIn(change.Body).Should().Equal(RoleId);
	}

	[Theory]
	[MemberData(nameof(RoleChangeFailures))]
	public async Task AssignAndRemoveRoleAsync_ManagementApiFails_ReturnsStableCodeAndFixedMessage(string call,
		string failure, string expectedCode)
	{
		// Arrange
		using FakeManagementApiHandler handler = new();
		Fail(handler, failure);
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		// Act
		Result result = call == "assign"
			? await api.AssignRoleAsync(UserId, RoleId, cancellationToken)
			: await api.RemoveRoleAsync(UserId, RoleId, cancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(expectedCode, FixedMessageFor(expectedCode)));
		result.Error!.Message.Should().NotContain(Auth0ErrorText);
	}

	[Theory]
	[InlineData("assign", FakeManagementApiHandler.UserNotFoundErrorCode, "User.NotFound")]
	[InlineData("assign", null, "Role.NotFound")]
	[InlineData("assign", "inexistent_role", "Role.NotFound")]
	[InlineData("remove", FakeManagementApiHandler.UserNotFoundErrorCode, "User.NotFound")]
	[InlineData("remove", null, "Role.NotFound")]
	[InlineData("remove", "inexistent_role", "Role.NotFound")]
	public async Task AssignAndRemoveRoleAsync_ManagementApiReturns404_MapsErrorCodeToUserOrRoleNotFound(string call,
		string? errorCode, string expectedCode)
	{
		// Arrange
		using FakeManagementApiHandler handler = new()
		{
			ApiFailure = HttpStatusCode.NotFound,
			FailureBody = errorCode is null
				? $$"""{"statusCode":404,"error":"Not Found","message":"{{Auth0ErrorText}}"}"""
				: $$"""{"statusCode":404,"error":"Not Found","message":"{{Auth0ErrorText}}","errorCode":"{{errorCode}}"}""",
		};
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		// Act
		Result result = call == "assign"
			? await api.AssignRoleAsync(UserId, RoleId, cancellationToken)
			: await api.RemoveRoleAsync(UserId, RoleId, cancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(expectedCode, FixedMessageFor(expectedCode)));
		result.Error!.Message.Should().NotContain(Auth0ErrorText);
	}

	[Theory]
	[InlineData("Front-line staff")]
	[InlineData(null)]
	public async Task CreateRoleAsync_ManagementApiAccepts_PostsNameAndDescriptionAndReturnsTheRole(
		string? description)
	{
		// Arrange
		using FakeManagementApiHandler handler = new();
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result<RoleSummary> result =
			await api.CreateRoleAsync("Support", description, TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		result.Value.Should().Be(new RoleSummary("rol_new", "Support"));
		handler.ApiRequests.Should().ContainSingle(request =>
			request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath == "/api/v2/roles");
		string body = handler.RoleCreations.Should().ContainSingle().Subject;
		using JsonDocument document = JsonDocument.Parse(body);
		document.RootElement.GetProperty("name").GetString().Should().Be("Support");
		string? sentDescription =
			document.RootElement.TryGetProperty("description", out JsonElement element) &&
			element.ValueKind == JsonValueKind.String
				? element.GetString()
				: null;
		sentDescription.Should().Be(description);
	}

	[Theory]
	[InlineData("409", "Role.AlreadyExists", "A Role with that name already exists.")]
	[InlineData("429", "ManagementApi.RateLimited",
		"Auth0 is receiving too many requests. Wait a moment and try again.")]
	[InlineData("403", "ManagementApi.Forbidden",
		"The app isn't allowed to do that in Auth0. Check the Machine to Machine application's scopes.")]
	[InlineData("500", "ManagementApi.Unavailable", "Auth0 couldn't be reached. Try again later.")]
	public async Task CreateRoleAsync_ManagementApiFails_ReturnsStableCodeAndFixedMessage(string failure,
		string expectedCode, string expectedMessage)
	{
		// Arrange
		using FakeManagementApiHandler handler = new();
		Fail(handler, failure);
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result<RoleSummary> result =
			await api.CreateRoleAsync("Support", "Front-line staff", TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(expectedCode, expectedMessage));
		result.Error!.Message.Should().NotContain(Auth0ErrorText);
	}

	[Theory]
	[MemberData(nameof(ProfileUpdates))]
	public async Task UpdateProfileFieldsAsync_SomeFieldsSet_PatchesTheUserWithOnlyThoseFields(SentFields sent)
	{
		// Arrange
		ProfileFields fields = sent switch
		{
			SentFields.OnlyTheGivenName => new ProfileFields(null, "Augusta", null, null, null, null),
			SentFields.AllSix => new ProfileFields("Augusta Ada King", "Augusta", "King", "countess",
				"https://example.com/augusta.png", "augusta@example.com"),
			_ => throw new ArgumentOutOfRangeException(nameof(sent), sent, null),
		};
		Dictionary<string, string?> expected = sent == SentFields.OnlyTheGivenName
			? new() { ["given_name"] = "Augusta" }
			: new()
			{
				["name"] = "Augusta Ada King",
				["given_name"] = "Augusta",
				["family_name"] = "King",
				["nickname"] = "countess",
				["picture"] = "https://example.com/augusta.png",
				["email"] = "augusta@example.com",
			};
		using FakeManagementApiHandler handler = new();
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result result = await api.UpdateProfileFieldsAsync(UserId, fields, TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		handler.ApiRequests.Should().ContainSingle();
		FakeUserUpdate update = handler.UserUpdates.Should().ContainSingle().Subject;
		update.Method.Should().Be(HttpMethod.Patch);
		update.Path.Should().Be("/api/v2/users/auth0%7Cada");
		using JsonDocument body = JsonDocument.Parse(update.Body);
		Dictionary<string, string?> properties = body.RootElement.EnumerateObject().ToDictionary(
			property => property.Name,
			property => property.Value.ValueKind == JsonValueKind.Null ? null : property.Value.ToString());
		properties.Should().Equal(expected);
	}

	[Fact]
	public async Task GetProfileFieldsAsync_UserExists_ReturnsTheSixFields()
	{
		// Arrange
		using FakeManagementApiHandler handler = new()
		{
			UserProfiles =
			[
				new FakeUserProfile("auth0|grace", "Grace Hopper", "Grace", "Hopper", "amazing",
					"https://example.com/grace.png", "grace@example.com"),
				new FakeUserProfile(UserId, "Ada Lovelace", "Ada", "Lovelace", "countess",
					"https://example.com/ada.png", "ada@example.com"),
			],
		};
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result<ProfileFields> result = await api.GetProfileFieldsAsync(UserId, TestContext.Current.CancellationToken);

		// Assert
		result.Success.Should().BeTrue();
		result.Value.Should().Be(new ProfileFields("Ada Lovelace", "Ada", "Lovelace", "countess",
			"https://example.com/ada.png", "ada@example.com"));
		HttpRequestMessage request = handler.ApiRequests.Should().ContainSingle().Subject;
		request.Method.Should().Be(HttpMethod.Get);
		request.RequestUri!.AbsolutePath.Should().Be("/api/v2/users/auth0%7Cada");
		handler.UserUpdates.Should().BeEmpty();
	}

	[Theory]
	[MemberData(nameof(ProfileCallFailures))]
	public async Task ProfileFieldCalls_ManagementApiFails_ReturnStableCodeAndFixedMessage(ProfileCall call,
		string failure, string expectedCode, string expectedMessage)
	{
		// Arrange
		using FakeManagementApiHandler handler = new();
		Fail(handler, failure);
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		// Act
		Result result = call == ProfileCall.Update
			? await api.UpdateProfileFieldsAsync(UserId, new ProfileFields("Augusta Ada King", null, null, null, null, null),
				cancellationToken)
			: await api.GetProfileFieldsAsync(UserId, cancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(expectedCode, expectedMessage));
		result.Error!.Message.Should().NotContain(Auth0ErrorText);
	}

	[Theory]
	[MemberData(nameof(ProfileUpdateFailures))]
	public async Task UpdateProfileFieldsAsync_ManagementApiFails_LogsStatusAndErrorCodeButNotTheSentFields(int status,
		string errorCode)
	{
		// Arrange
		const string sentEmail = "augusta-7f3a@example.com";
		using FakeManagementApiHandler handler = new()
		{
			ApiFailure = (HttpStatusCode)status,
			FailureBody =
				$$"""{"statusCode":{{status}},"error":"Bad Request",""" +
				$$""" "message":"Payload validation error: '{{sentEmail}}' is not allowed",""" +
				$$""" "errorCode":"{{errorCode}}","submittedEmail":"{{sentEmail}}"}""",
		};
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result result = await api.UpdateProfileFieldsAsync(UserId,
			new ProfileFields("Augusta Ada King", null, null, null, null, sentEmail), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		string entry = logs.Messages.Should()
			.ContainSingle(message => message.Contains("UpdateProfileFieldsAsync", StringComparison.Ordinal)).Subject;
		entry.Should().Contain(status.ToString(System.Globalization.CultureInfo.InvariantCulture))
			.And.Contain(errorCode);
		logs.Messages.Should().AllSatisfy(message => message.Should().NotContain(sentEmail));
	}

	[Fact]
	public async Task UpdateProfileFieldsAsync_ManagementApiFailsWithUntypedStatus_LogsStatusButNotTheSentFields()
	{
		// Arrange
		// A 500 has no error type of its own in the SDK, so the exception carries no Description and no ErrorCode, only
		// the raw body. That's the path where the body could be logged instead.
		const string sentEmail = "augusta-7f3a@example.com";
		using FakeManagementApiHandler handler = new()
		{
			ApiFailure = HttpStatusCode.InternalServerError,
			FailureBody =
				"""{"statusCode":500,"error":"Internal Server Error",""" +
				$$""" "message":"Payload validation error: '{{sentEmail}}' is not allowed",""" +
				$$""" "errorCode":"server_error","submittedEmail":"{{sentEmail}}"}""",
		};
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();

		// Act
		Result result = await api.UpdateProfileFieldsAsync(UserId,
			new ProfileFields("Augusta Ada King", null, null, null, null, sentEmail), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		string entry = logs.Messages.Should()
			.ContainSingle(message => message.Contains("UpdateProfileFieldsAsync", StringComparison.Ordinal)).Subject;
		entry.Should().Contain("500").And.Contain("none");
		logs.Messages.Should().AllSatisfy(message => message.Should().NotContain(sentEmail));
	}

	[Theory]
	[MemberData(nameof(RoleChangeLoggedFailures))]
	public async Task AssignAndRemoveRoleAsync_ManagementApiFails_LogAuth0ErrorTextButKeepItOutOfTheMessage(
		RoleChange call, string failure)
	{
		// Arrange
		using FakeManagementApiHandler handler = new();
		Fail(handler, failure);
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;
		string operation = call == RoleChange.Assign ? "AssignRoleAsync" : "RemoveRoleAsync";

		// Act
		Result result = call == RoleChange.Assign
			? await api.AssignRoleAsync(UserId, RoleId, cancellationToken)
			: await api.RemoveRoleAsync(UserId, RoleId, cancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error!.Message.Should().NotContain(Auth0ErrorText);
		logs.Messages.Should().Contain(message =>
			message.Contains(Auth0ErrorText, StringComparison.Ordinal) &&
			message.Contains(operation, StringComparison.Ordinal));
	}

	[Fact]
	public async Task ListUsersAsync_CallerCancels_ThrowsOperationCanceledException()
	{
		// Arrange
		using FakeManagementApiHandler handler = new() { UserPages = [[new FakeUser("auth0|1", "Ada", null)]] };
		using CapturingLoggerProvider logs = new();
		using ServiceProvider provider = ServicesWith(handler, logs);
		IManagementApi api = provider.GetRequiredService<IManagementApi>();
		using CancellationTokenSource cancellation = new();
		await cancellation.CancelAsync();

		// Act
		Func<Task> act = () => api.ListUsersAsync(cancellation.Token);

		// Assert
		await act.Should().ThrowAsync<OperationCanceledException>();
	}

	private static void Fail(FakeManagementApiHandler handler, string failure)
	{
		switch (failure)
		{
			case "token-401":
				handler.TokenFailure = HttpStatusCode.Unauthorized;
				handler.FailureBody =
					$$"""{"error":"access_denied","error_description":"{{Auth0ErrorText}}","message":"{{Auth0ErrorText}}"}""";
				break;
			case "network":
				handler.ThrowOnApiCall = true;
				break;
			case "timeout":
				handler.TimeOutOnApiCall = true;
				break;
			case "404-user":
				handler.ApiFailure = HttpStatusCode.NotFound;
				handler.FailureBody =
					$$"""{"statusCode":404,"error":"Not Found","message":"{{Auth0ErrorText}}","errorCode":"{{FakeManagementApiHandler.UserNotFoundErrorCode}}"}""";
				break;
			case "404-role":
				handler.ApiFailure = HttpStatusCode.NotFound;
				handler.FailureBody =
					$$"""{"statusCode":404,"error":"Not Found","message":"{{Auth0ErrorText}}"}""";
				break;
			default:
				int status = int.Parse(failure, System.Globalization.CultureInfo.InvariantCulture);
				handler.ApiFailure = (HttpStatusCode)status;
				handler.FailureBody =
					$$"""{"statusCode":{{status}},"error":"Failure","message":"{{Auth0ErrorText}}","errorCode":"failure"}""";
				break;
		}
	}

	private static string[] RolesIn(string body)
	{
		using JsonDocument document = JsonDocument.Parse(body);
		return [.. document.RootElement.GetProperty("roles").EnumerateArray().Select(role => role.GetString() ?? string.Empty)];
	}

	private static string FixedMessageFor(string code) => code switch
	{
		ManagementApiErrors.UserNotFound => ManagementApiErrors.UserNotFoundMessage,
		ManagementApiErrors.RoleNotFound => ManagementApiErrors.RoleNotFoundMessage,
		ManagementApiErrors.Forbidden => ManagementApiErrors.ForbiddenMessage,
		ManagementApiErrors.RateLimited => ManagementApiErrors.RateLimitedMessage,
		_ => ManagementApiErrors.UnavailableMessage,
	};

	private static async Task<Result> ListAsync(IManagementApi api, string list, CancellationToken cancellationToken)
	{
		return list switch
		{
			"users" => await api.ListUsersAsync(cancellationToken),
			"roles" => await api.ListRolesAsync(cancellationToken),
			"user-roles" => await api.ListUserRolesAsync(UserId, cancellationToken),
			_ => await api.ListRoleMembersAsync(RoleId, cancellationToken),
		};
	}

	// The Users feature as the app registers it, over in-memory Management settings, with the fake handler as the
	// primary handler of its HTTP client and every log, down to Trace, captured.
	private static ServiceProvider ServicesWith(FakeManagementApiHandler handler, CapturingLoggerProvider logs,
		string? audience = null)
	{
		Dictionary<string, string?> settings = new()
		{
			["Auth0:Management:Domain"] = Domain,
			["Auth0:Management:ClientId"] = "placeholder-management-client-id",
			["Auth0:Management:ClientSecret"] = ClientSecret,
		};
		if (audience is not null)
		{
			settings["Auth0:Management:Audience"] = audience;
		}

		IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
		ServiceCollection services = new();
		services.AddSingleton(configuration);
		services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(logs));
		services.AddUsersFeature(configuration);
		services.AddHttpClient(Auth0ManagementApi.HttpClientName)
			.ConfigurePrimaryHttpMessageHandler(() => handler);

		return services.BuildServiceProvider();
	}

	internal sealed class CapturingLoggerProvider : ILoggerProvider
	{
		public ConcurrentQueue<string> Messages { get; } = new();

		public ILogger CreateLogger(string categoryName) => new CapturingLogger(Messages);

		public void Dispose()
		{
		}

		private sealed class CapturingLogger(ConcurrentQueue<string> messages) : ILogger
		{
			public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

			public bool IsEnabled(LogLevel logLevel) => true;

			public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
				Func<TState, Exception?, string> formatter)
			{
				messages.Enqueue($"{formatter(state, exception)} {exception}");
			}
		}
	}
}
