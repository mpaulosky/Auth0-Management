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
	private const string UserName = "Ada Lovelace";
	private const string UserEmail = "ada@example.com";
	private const string Auth0Message = "a failure message from the boundary";

	private readonly IManagementApi _managementApi = Substitute.For<IManagementApi>();
	private readonly CapturingLogger _logger = new();

	public static TheoryData<string> BoundaryFailures => new()
	{
		ManagementApiErrors.RateLimited,
		ManagementApiErrors.Unavailable,
		ManagementApiErrors.RoleNotFound,
	};

	[Theory]
	[InlineData("only the Viewer Role")]
	[InlineData("Roles named like Admin but not exactly")]
	[InlineData("no NameIdentifier claim")]
	public async Task IsStillValidAsync_AdminNoLongerHoldsAdminRoleInTenant_ReturnsFalse(string scenario)
	{
		// Arrange
		ClaimsPrincipal user = Admin();
		switch (scenario)
		{
			case "only the Viewer Role":
				SetUserRoles(new RoleSummary("rol_viewer", "Viewer"));
				break;
			case "Roles named like Admin but not exactly":
				SetUserRoles(new RoleSummary("rol_admins", "Admins"), new RoleSummary("rol_lower", "admin"));
				break;
			default:
				user = Admin(withNameIdentifier: false);
				SetUserRoles(new RoleSummary("rol_admin", ApplicationConstants.AdminRole));
				break;
		}

		// Act
		bool valid = await CreateHandler().IsStillValidAsync(user, TestContext.Current.CancellationToken);

		// Assert
		valid.Should().BeFalse(scenario);
		if (scenario == "no NameIdentifier claim")
		{
			_managementApi.ReceivedCalls().Should().BeEmpty();
		}
	}

	[Theory]
	[InlineData("")]
	[InlineData(" ")]
	[InlineData("\t")]
	public async Task IsStillValidAsync_AdminWithBlankIdentifier_ReturnsFalseWithoutCallingManagementApi(
		string userId)
	{
		// Arrange
		ClaimsPrincipal user = SignedIn(
			new Claim(ClaimTypes.Role, ApplicationConstants.AdminRole),
			new Claim(ClaimTypes.NameIdentifier, userId));

		// Act
		bool valid = await CreateHandler().IsStillValidAsync(user, TestContext.Current.CancellationToken);

		// Assert
		valid.Should().BeFalse();
		_managementApi.ReceivedCalls().Should().BeEmpty();
	}

	[Fact]
	public async Task IsStillValidAsync_AdminStillMemberOfAdminRole_ReturnsTrue()
	{
		// Arrange
		SetUserRoles(new RoleSummary("rol_viewer", "Viewer"), new RoleSummary("rol_admin", ApplicationConstants.AdminRole));

		// Act
		bool valid = await CreateHandler().IsStillValidAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		valid.Should().BeTrue();
		_managementApi.ReceivedCalls().Should().ContainSingle();
		await _managementApi.Received(1).ListUserRolesAsync(AdminUserId, Arg.Any<CancellationToken>());
		await _managementApi.DidNotReceive().ListRolesAsync(Arg.Any<CancellationToken>());
		await _managementApi.DidNotReceive().ListRoleMembersAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
	}

	[Theory]
	[InlineData("User.NotFound")]
	[InlineData("no Roles")]
	public async Task IsStillValidAsync_UserDeletedFromTenant_ReturnsFalseWithoutLogging(string scenario)
	{
		// Arrange
		if (scenario == "no Roles")
		{
			SetUserRoles();
		}
		else
		{
			SetFailure(ManagementApiErrors.UserNotFound);
		}

		// Act
		bool valid = await CreateHandler().IsStillValidAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		valid.Should().BeFalse(scenario);
		_logger.Entries.Should().BeEmpty(scenario);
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
	public async Task IsStillValidAsync_ManagementApiFails_ReturnsTrue(string code)
	{
		// Arrange
		SetFailure(code);

		// Act
		bool valid = await CreateHandler().IsStillValidAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		valid.Should().BeTrue();
	}

	[Theory]
	[MemberData(nameof(BoundaryFailures))]
	public async Task IsStillValidAsync_ManagementApiFails_LogsWarningWithCodeAndNoSecrets(string code)
	{
		// Arrange
		SetFailure(code);

		// Act
		await CreateHandler().IsStillValidAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		_logger.Entries.Should().ContainSingle();
		(LogLevel level, string message) = _logger.Entries.Single();
		level.Should().Be(LogLevel.Warning);
		message.Should().Contain(code);
		message.Should().NotContainAny(UserName, UserEmail, "Bearer", "token", "secret");
	}

	[Fact]
	public async Task IsStillValidAsync_ManagementApiForbidden_ReturnsFalse()
	{
		// Arrange
		SetFailure(ManagementApiErrors.Forbidden);

		// Act
		bool valid = await CreateHandler().IsStillValidAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		valid.Should().BeFalse();
	}

	[Fact]
	public async Task IsStillValidAsync_ManagementApiForbidden_LogsErrorWithCodeAndNoSecrets()
	{
		// Arrange
		SetFailure(ManagementApiErrors.Forbidden);

		// Act
		await CreateHandler().IsStillValidAsync(Admin(), TestContext.Current.CancellationToken);

		// Assert
		_logger.Entries.Should().ContainSingle();
		(LogLevel level, string message) = _logger.Entries.Single();
		level.Should().Be(LogLevel.Error);
		message.Should().Contain(ManagementApiErrors.Forbidden);
		message.Should().NotContainAny(UserName, UserEmail, "Bearer", "token", "secret");
	}

	// A cancellation the caller asked for propagates rather than being swallowed as a failed call that keeps the state.
	[Fact]
	public async Task IsStillValidAsync_CallerCancels_ThrowsOperationCanceledException()
	{
		// Arrange
		using CancellationTokenSource cancellation = new();
		await cancellation.CancelAsync();
		_managementApi.ListUserRolesAsync(AdminUserId, Arg.Any<CancellationToken>())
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

	private void SetUserRoles(params RoleSummary[] roles)
	{
		_managementApi.ListUserRolesAsync(AdminUserId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>(roles));
	}

	private void SetFailure(string code)
	{
		_managementApi.ListUserRolesAsync(AdminUserId, Arg.Any<CancellationToken>())
			.Returns(Result.Fail<IReadOnlyList<RoleSummary>>(code, Auth0Message));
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
