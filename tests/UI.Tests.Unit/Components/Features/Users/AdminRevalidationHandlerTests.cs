// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminRevalidationHandlerTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Unit
// =============================================

using System.Collections.Concurrent;
using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.Extensions.Logging;

using UI.Components.Features.Users;

using TestContext = Xunit.TestContext;

namespace UI.Tests.Unit.Components.Features.Users;

public class AdminRevalidationHandlerTests
{
	private const string AdminUserId = "auth0|ada";
	private const string AdminRoleId = "rol_admin";
	private const string UserName = "Ada Lovelace";
	private const string UserEmail = "ada@example.com";
	private const string Auth0Message = "a failure message from the boundary";

	private readonly IManagementApi _managementApi = Substitute.For<IManagementApi>();
	private readonly CapturingLogger _logger = new();

	public static TheoryData<string, string> BoundaryFailures
	{
		get
		{
			TheoryData<string, string> data = [];
			foreach (string call in new[] { "roles", "members" })
			{
				data.Add(call, ManagementApiErrors.RateLimited);
				data.Add(call, ManagementApiErrors.Unavailable);
			}

			data.Add("members", ManagementApiErrors.RoleNotFound);

			return data;
		}
	}

	[Theory]
	[InlineData("removed from the Role's members")]
	[InlineData("Admin Role gone from the Tenant")]
	[InlineData("no NameIdentifier claim")]
	public async Task IsStillValidAsync_AdminNoLongerHoldsAdminRoleInTenant_ReturnsFalse(string scenario)
	{
		// Arrange
		ClaimsPrincipal user = Admin();
		switch (scenario)
		{
			case "removed from the Role's members":
				SetRoles(new RoleSummary(AdminRoleId, ApplicationConstants.AdminRole));
				SetMembers(AdminRoleId, new UserSummary("auth0|grace", "Grace Hopper", "grace@example.com"));
				break;
			case "Admin Role gone from the Tenant":
				SetRoles(new RoleSummary("rol_viewer", "Viewer"), new RoleSummary("rol_admins", "Admins"));
				SetMembers("rol_viewer", new UserSummary(AdminUserId, UserName, UserEmail));
				SetMembers("rol_admins", new UserSummary(AdminUserId, UserName, UserEmail));
				break;
			default:
				user = Admin(withNameIdentifier: false);
				SetRoles(new RoleSummary(AdminRoleId, ApplicationConstants.AdminRole));
				SetMembers(AdminRoleId, new UserSummary(AdminUserId, UserName, UserEmail));
				break;
		}

		// Act
		bool valid = await CreateHandler().IsStillValidAsync(user, TestContext.Current.CancellationToken);

		// Assert
		valid.Should().BeFalse(scenario);
	}

	[Fact]
	public async Task IsStillValidAsync_AdminStillMemberOfAdminRole_ReturnsTrue()
	{
		// Arrange
		SetRoles(new RoleSummary("rol_viewer", "Viewer"), new RoleSummary(AdminRoleId, ApplicationConstants.AdminRole));
		SetMembers(AdminRoleId, new UserSummary("auth0|grace", "Grace Hopper", "grace@example.com"),
			new UserSummary(AdminUserId, UserName, UserEmail));

		// Act
		bool valid = await CreateHandler().IsStillValidAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		valid.Should().BeTrue();
		await _managementApi.Received(1).ListRoleMembersAsync(AdminRoleId, Arg.Any<CancellationToken>());
	}

	[Theory]
	[InlineData("signed in with another Role")]
	[InlineData("signed in with no Role")]
	[InlineData("unauthenticated")]
	public async Task IsStillValidAsync_PrincipalNotAdmin_ReturnsTrueWithoutCallingManagementApi(string scenario)
	{
		// Arrange
		ClaimsPrincipal user = scenario switch
		{
			"signed in with another Role" => SignedIn(new Claim(ClaimTypes.Role, "Viewer")),
			"signed in with no Role" => SignedIn(),

			// Claims without an authentication type make an unauthenticated identity, even with the Admin Role.
			_ => new ClaimsPrincipal(new ClaimsIdentity([
				new Claim(ClaimTypes.NameIdentifier, AdminUserId),
				new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole),
			])),
		};

		// Act
		bool valid = await CreateHandler().IsStillValidAsync(user, TestContext.Current.CancellationToken);

		// Assert
		valid.Should().BeTrue(scenario);
		_managementApi.ReceivedCalls().Should().BeEmpty();
	}

	[Theory]
	[MemberData(nameof(BoundaryFailures))]
	public async Task IsStillValidAsync_ManagementApiFails_ReturnsTrue(string failingCall, string code)
	{
		// Arrange
		SetFailure(failingCall, code);

		// Act
		bool valid = await CreateHandler().IsStillValidAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		valid.Should().BeTrue();
	}

	[Theory]
	[MemberData(nameof(BoundaryFailures))]
	public async Task IsStillValidAsync_ManagementApiFails_LogsWarningWithCodeAndNoSecrets(string failingCall,
		string code)
	{
		// Arrange
		SetFailure(failingCall, code);

		// Act
		await CreateHandler().IsStillValidAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		_logger.Entries.Should().ContainSingle();
		(LogLevel level, string message) = _logger.Entries.Single();
		level.Should().Be(LogLevel.Warning);
		message.Should().Contain(code);
		message.Should().NotContainAny(UserName, UserEmail, "Bearer", "token", "secret");
	}

	[Theory]
	[InlineData("roles")]
	[InlineData("members")]
	public async Task IsStillValidAsync_ManagementApiForbidden_ReturnsFalse(string failingCall)
	{
		// Arrange
		SetFailure(failingCall, ManagementApiErrors.Forbidden);

		// Act
		bool valid = await CreateHandler().IsStillValidAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		valid.Should().BeFalse();
	}

	[Theory]
	[InlineData("roles")]
	[InlineData("members")]
	public async Task IsStillValidAsync_ManagementApiForbidden_LogsErrorWithCodeAndNoSecrets(string failingCall)
	{
		// Arrange
		SetFailure(failingCall, ManagementApiErrors.Forbidden);

		// Act
		await CreateHandler().IsStillValidAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		_logger.Entries.Should().ContainSingle();
		(LogLevel level, string message) = _logger.Entries.Single();
		level.Should().Be(LogLevel.Error);
		message.Should().Contain(ManagementApiErrors.Forbidden);
		message.Should().NotContainAny(UserName, UserEmail, "Bearer", "token", "secret");
	}

	// Not named in the spec: the spec requires a cancellation the caller asked for to propagate rather than be
	// swallowed as a failed call that keeps the state.
	[Fact]
	public async Task IsStillValidAsync_CallerCancels_ThrowsOperationCanceledException()
	{
		// Arrange
		using CancellationTokenSource cancellation = new();
		await cancellation.CancelAsync();
		_managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns<Task<Result<IReadOnlyList<RoleSummary>>>>(call =>
				Task.FromCanceled<Result<IReadOnlyList<RoleSummary>>>(call.Arg<CancellationToken>()));

		// Act
		Func<Task> act = () => CreateHandler().IsStillValidAsync(Admin(), cancellation.Token);

		// Assert
		await act.Should().ThrowAsync<OperationCanceledException>();
		_logger.Entries.Should().BeEmpty();
	}

	private static ClaimsPrincipal Admin(bool withNameIdentifier = true)
	{
		List<Claim> claims =
		[
			new(ClaimTypes.Name, UserName),
			new(ClaimTypes.Email, UserEmail),
			new(ClaimTypes.Role, ApplicationConstants.AdminRole),
		];
		if (withNameIdentifier)
		{
			claims.Add(new Claim(ClaimTypes.NameIdentifier, AdminUserId));
		}

		return SignedIn([.. claims]);
	}

	private static ClaimsPrincipal SignedIn(params Claim[] claims)
	{
		return new ClaimsPrincipal(new ClaimsIdentity(claims, "Cookies"));
	}

	private AdminRevalidationHandler CreateHandler()
	{
		return new AdminRevalidationHandler(_managementApi, _logger);
	}

	private void SetRoles(params RoleSummary[] roles)
	{
		_managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>(roles));
	}

	private void SetMembers(string roleId, params UserSummary[] members)
	{
		_managementApi.ListRoleMembersAsync(roleId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<UserSummary>>(members));
	}

	private void SetFailure(string failingCall, string code)
	{
		if (failingCall == "roles")
		{
			_managementApi.ListRolesAsync(Arg.Any<CancellationToken>())
				.Returns(Result.Fail<IReadOnlyList<RoleSummary>>(code, Auth0Message));
		}
		else
		{
			SetRoles(new RoleSummary(AdminRoleId, ApplicationConstants.AdminRole));
			_managementApi.ListRoleMembersAsync(AdminRoleId, Arg.Any<CancellationToken>())
				.Returns(Result.Fail<IReadOnlyList<UserSummary>>(code, Auth0Message));
		}
	}

	private sealed class CapturingLogger : ILogger<AdminRevalidationHandler>
	{
		public ConcurrentQueue<(LogLevel Level, string Message)> Entries { get; } = new();

		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

		public bool IsEnabled(LogLevel logLevel) => true;

		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
			Func<TState, Exception?, string> formatter)
		{
			Entries.Enqueue((logLevel, $"{formatter(state, exception)} {exception}"));
		}
	}
}
