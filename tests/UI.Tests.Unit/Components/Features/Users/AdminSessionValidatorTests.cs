// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminSessionValidatorTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Unit
// =============================================

using System.Globalization;
using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using UI.Components.Features.Authentication;
using UI.Components.Features.Users;

namespace UI.Tests.Unit.Components.Features.Users;

public class AdminSessionValidatorTests
{
	private const string AdminUserId = "auth0|ada";
	private const string AdminRoleId = "rol_admin";

	private static readonly TimeSpan s_interval = TimeSpan.FromMinutes(10);
	private static readonly DateTimeOffset s_now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

	private readonly IManagementApi _managementApi = Substitute.For<IManagementApi>();
	private readonly IAuthenticationService _authenticationService = Substitute.For<IAuthenticationService>();
	private readonly SettableTimeProvider _timeProvider = new(s_now);
	private readonly AdminRemovals _removals = new();

	public static TheoryData<string, string> OtherFailures => new()
	{
		{ "roles", ManagementApiErrors.RateLimited },
		{ "roles", ManagementApiErrors.Unavailable },
		{ "members", ManagementApiErrors.RateLimited },
		{ "members", ManagementApiErrors.Unavailable },
		{ "members", ManagementApiErrors.RoleNotFound },
	};

	[Theory]
	[InlineData("removed from the Role's members")]
	[InlineData("Admin Role gone from the Tenant")]
	[InlineData("no NameIdentifier claim")]
	public async Task ValidatePrincipalAsync_AdminNoLongerHoldsAdminRoleInTenant_RejectsPrincipalAndSignsOut(
		string scenario)
	{
		// Arrange
		ClaimsPrincipal principal = CookieAdmin();
		switch (scenario)
		{
			case "removed from the Role's members":
				SetRoles(new RoleSummary(AdminRoleId, ApplicationConstants.AdminRole));
				SetMembers(AdminRoleId, new UserSummary("auth0|grace", "Grace Hopper", "grace@example.com"));
				break;
			case "Admin Role gone from the Tenant":
				SetRoles(new RoleSummary("rol_viewer", "Viewer"));
				SetMembers("rol_viewer", new UserSummary(AdminUserId, "Ada Lovelace", "ada@example.com"));
				break;
			default:
				principal = CookieAdmin(withNameIdentifier: false);
				SetRoles(new RoleSummary(AdminRoleId, ApplicationConstants.AdminRole));
				SetMembers(AdminRoleId, new UserSummary(AdminUserId, "Ada Lovelace", "ada@example.com"));
				break;
		}

		CookieValidatePrincipalContext context = ValidateContext(new AuthenticationTicket(principal,
			CookieAuthenticationDefaults.AuthenticationScheme));

		// Act
		await CreateValidator().ValidatePrincipalAsync(context);

		// Assert
		context.Principal.Should().BeNull(scenario);
		await _authenticationService.Received(1).SignOutAsync(context.HttpContext,
			CookieAuthenticationDefaults.AuthenticationScheme, Arg.Any<AuthenticationProperties?>());
	}

	[Theory]
	[InlineData("no recorded check")]
	[InlineData("recorded check exactly one Interval ago")]
	public async Task ValidatePrincipalAsync_AdminStillMemberAndCheckDue_KeepsPrincipalAndRecordsCheck(string scenario)
	{
		// Arrange
		SetAdminStillMember();
		ClaimsPrincipal principal = CookieAdmin();
		AuthenticationProperties properties = new();
		if (scenario == "recorded check exactly one Interval ago")
		{
			properties.Items[AdminSessionValidator.LastCheckItemKey] =
				(s_now - s_interval).ToString("O", CultureInfo.InvariantCulture);
		}

		CookieValidatePrincipalContext context = ValidateContext(new AuthenticationTicket(principal, properties,
			CookieAuthenticationDefaults.AuthenticationScheme));

		// Act
		await CreateValidator().ValidatePrincipalAsync(context);

		// Assert
		context.Principal.Should().BeSameAs(principal, scenario);
		principal.Claims.Should().NotContain(claim => claim.Type == ClaimTypes.Role);
		context.ShouldRenew.Should().BeTrue();
		RecordedCheck(context.Properties).Should().Be(s_now);
		await _managementApi.Received(1).ListRoleMembersAsync(AdminRoleId, Arg.Any<CancellationToken>());
		await _authenticationService.DidNotReceiveWithAnyArgs()
			.SignOutAsync(default!, default, default);
	}

	[Theory]
	[InlineData(-1, 1)]
	[InlineData(0, 2)]
	public async Task ValidatePrincipalAsync_SecondRequest_CallsManagementApiOnlyOncePerInterval(
		int secondsFromInterval, int expectedRoleListings)
	{
		// Arrange
		SetAdminStillMember();
		ClaimsPrincipal principal = CookieAdmin();
		AuthenticationTicket ticket = new(principal, CookieAuthenticationDefaults.AuthenticationScheme);
		AdminSessionValidator validator = CreateValidator();
		await validator.ValidatePrincipalAsync(ValidateContext(ticket));
		_timeProvider.Now = s_now + s_interval + TimeSpan.FromSeconds(secondsFromInterval);
		CookieValidatePrincipalContext second = ValidateContext(ticket);

		// Act
		await validator.ValidatePrincipalAsync(second);

		// Assert
		second.Principal.Should().BeSameAs(principal);
		await _managementApi.Received(expectedRoleListings).ListRolesAsync(Arg.Any<CancellationToken>());
		await _authenticationService.DidNotReceiveWithAnyArgs()
			.SignOutAsync(default!, default, default);
	}

	[Fact]
	public async Task ValidatePrincipalAsync_RemovalRemembered_RejectsWithoutCallingManagementApi()
	{
		// Arrange
		SetAdminStillMember();
		_removals.Remember(AdminUserId);
		AuthenticationProperties properties = new();
		properties.Items[AdminSessionValidator.LastCheckItemKey] = s_now.ToString("O", CultureInfo.InvariantCulture);
		CookieValidatePrincipalContext context = ValidateContext(new AuthenticationTicket(CookieAdmin(), properties,
			CookieAuthenticationDefaults.AuthenticationScheme));

		// Act
		await CreateValidator().ValidatePrincipalAsync(context);

		// Assert
		context.Principal.Should().BeNull();
		await _authenticationService.Received(1).SignOutAsync(context.HttpContext,
			CookieAuthenticationDefaults.AuthenticationScheme, Arg.Any<AuthenticationProperties?>());
		_managementApi.ReceivedCalls().Should().BeEmpty();
	}

	[Fact]
	public async Task ValidatePrincipalAsync_RequestTimeCheckFindsRemoval_RemembersRemoval()
	{
		// Arrange
		SetRoles(new RoleSummary(AdminRoleId, ApplicationConstants.AdminRole));
		SetMembers(AdminRoleId, new UserSummary("auth0|grace", "Grace Hopper", "grace@example.com"));
		CookieValidatePrincipalContext context = ValidateContext(new AuthenticationTicket(CookieAdmin(),
			CookieAuthenticationDefaults.AuthenticationScheme));

		// Act
		await CreateValidator().ValidatePrincipalAsync(context);

		// Assert
		context.Principal.Should().BeNull();
		_removals.Contains(AdminUserId).Should().BeTrue();
	}

	[Fact]
	public async Task ValidatePrincipalAsync_SameTicketAfterRequestTimeRemoval_RejectsWithoutCallingManagementApi()
	{
		// Arrange
		SetRoles(new RoleSummary(AdminRoleId, ApplicationConstants.AdminRole));
		SetMembers(AdminRoleId, new UserSummary("auth0|grace", "Grace Hopper", "grace@example.com"));
		AuthenticationProperties properties = new();
		properties.Items[AdminSessionValidator.LastCheckItemKey] =
			(s_now - s_interval).ToString("O", CultureInfo.InvariantCulture);
		AuthenticationTicket ticket = new(CookieAdmin(), properties, CookieAuthenticationDefaults.AuthenticationScheme);
		AdminSessionValidator validator = CreateValidator();
		await validator.ValidatePrincipalAsync(ValidateContext(ticket));
		_managementApi.ClearReceivedCalls();
		CookieValidatePrincipalContext replay = ValidateContext(ticket);

		// Act
		await validator.ValidatePrincipalAsync(replay);

		// Assert
		replay.Principal.Should().BeNull();
		await _authenticationService.Received(1).SignOutAsync(replay.HttpContext,
			CookieAuthenticationDefaults.AuthenticationScheme, Arg.Any<AuthenticationProperties?>());
		_managementApi.ReceivedCalls().Should().BeEmpty();
	}

	[Fact]
	public async Task ValidatePrincipalAsync_PrincipalNotAdmin_KeepsPrincipalWithoutCallingManagementApi()
	{
		// Arrange
		ClaimsPrincipal principal = new(new ClaimsIdentity(
			[
				new Claim(ClaimTypes.NameIdentifier, AdminUserId),
				new Claim(Auth0Options.DefaultRoleClaimType, "Viewer"),
			],
			CookieAuthenticationDefaults.AuthenticationScheme));
		CookieValidatePrincipalContext context = ValidateContext(new AuthenticationTicket(principal,
			CookieAuthenticationDefaults.AuthenticationScheme));

		// Act
		await CreateValidator().ValidatePrincipalAsync(context);

		// Assert
		context.Principal.Should().BeSameAs(principal);
		context.ShouldRenew.Should().BeFalse();
		context.Properties.Items.Should().NotContainKey(AdminSessionValidator.LastCheckItemKey);
		_managementApi.ReceivedCalls().Should().BeEmpty();
		await _authenticationService.DidNotReceiveWithAnyArgs()
			.SignOutAsync(default!, default, default);
	}

	[Theory]
	[InlineData("roles")]
	[InlineData("members")]
	public async Task ValidatePrincipalAsync_ManagementApiForbidden_RejectsPrincipalAndSignsOut(string failingCall)
	{
		// Arrange
		SetFailure(failingCall, ManagementApiErrors.Forbidden);
		CookieValidatePrincipalContext context = ValidateContext(new AuthenticationTicket(CookieAdmin(),
			CookieAuthenticationDefaults.AuthenticationScheme));

		// Act
		await CreateValidator().ValidatePrincipalAsync(context);

		// Assert
		context.Principal.Should().BeNull();
		await _authenticationService.Received(1).SignOutAsync(context.HttpContext,
			CookieAuthenticationDefaults.AuthenticationScheme, Arg.Any<AuthenticationProperties?>());
	}

	[Theory]
	[MemberData(nameof(OtherFailures))]
	public async Task ValidatePrincipalAsync_ManagementApiFailsOtherwise_KeepsPrincipalAndRecordsCheck(
		string failingCall, string code)
	{
		// Arrange
		SetFailure(failingCall, code);
		ClaimsPrincipal principal = CookieAdmin();
		CookieValidatePrincipalContext context = ValidateContext(new AuthenticationTicket(principal,
			CookieAuthenticationDefaults.AuthenticationScheme));

		// Act
		await CreateValidator().ValidatePrincipalAsync(context);

		// Assert
		context.Principal.Should().BeSameAs(principal);
		context.ShouldRenew.Should().BeTrue();
		RecordedCheck(context.Properties).Should().Be(s_now);
		await _authenticationService.DidNotReceiveWithAnyArgs()
			.SignOutAsync(default!, default, default);
	}

	[Fact]
	public async Task SigningInAsync_RemovalRemembered_ForgetsRemovalAndRecordsCheck()
	{
		// Arrange
		_removals.Remember(AdminUserId);
		AuthenticationProperties properties = new();
		CookieSigningInContext context = new(CreateHttpContext(), CookieScheme(), new CookieAuthenticationOptions(),
			CookieAdmin(), properties, new CookieOptions());

		// Act
		await CreateValidator().SigningInAsync(context);

		// Assert
		_removals.Contains(AdminUserId).Should().BeFalse();
		RecordedCheck(properties).Should().Be(s_now);
	}

	private static DateTimeOffset? RecordedCheck(AuthenticationProperties properties)
	{
		return properties.Items.TryGetValue(AdminSessionValidator.LastCheckItemKey, out string? value) && value is not null
			? DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
			: null;
	}

	// A cookie's principal carries its Roles under the Auth0 role claim type, as the sign-in stored them, not under
	// ClaimTypes.Role: only the claims transformation maps them.
	private static ClaimsPrincipal CookieAdmin(bool withNameIdentifier = true)
	{
		List<Claim> claims = [new Claim(Auth0Options.DefaultRoleClaimType, ApplicationConstants.AdminRole)];
		if (withNameIdentifier)
		{
			claims.Add(new Claim(ClaimTypes.NameIdentifier, AdminUserId));
		}

		return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
	}

	private static AuthenticationScheme CookieScheme()
	{
		return new AuthenticationScheme(CookieAuthenticationDefaults.AuthenticationScheme, null,
			typeof(CookieAuthenticationHandler));
	}

	private CookieValidatePrincipalContext ValidateContext(AuthenticationTicket ticket)
	{
		return new CookieValidatePrincipalContext(CreateHttpContext(), CookieScheme(), new CookieAuthenticationOptions(),
			ticket);
	}

	private DefaultHttpContext CreateHttpContext()
	{
		ServiceCollection services = new();
		services.AddSingleton(_authenticationService);

		return new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
	}

	private AdminSessionValidator CreateValidator()
	{
		AdminRevalidationHandler handler = new(_managementApi, NullLogger<AdminRevalidationHandler>.Instance);

		return new AdminSessionValidator(handler, _removals,
			new RoleClaimsTransformation(Options.Create(new Auth0Options())), _timeProvider,
			Options.Create(new AdminRevalidationOptions { Interval = s_interval }));
	}

	private void SetAdminStillMember()
	{
		SetRoles(new RoleSummary(AdminRoleId, ApplicationConstants.AdminRole));
		SetMembers(AdminRoleId, new UserSummary(AdminUserId, "Ada Lovelace", "ada@example.com"));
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
				.Returns(Result.Fail<IReadOnlyList<RoleSummary>>(code, "a failure message from the boundary"));
			return;
		}

		SetRoles(new RoleSummary(AdminRoleId, ApplicationConstants.AdminRole));
		_managementApi.ListRoleMembersAsync(AdminRoleId, Arg.Any<CancellationToken>())
			.Returns(Result.Fail<IReadOnlyList<UserSummary>>(code, "a failure message from the boundary"));
	}

	// The repo has no FakeTimeProvider package, so the clock is a TimeProvider whose time a test sets.
	private sealed class SettableTimeProvider(DateTimeOffset now) : TimeProvider
	{
		public DateTimeOffset Now { get; set; } = now;

		public override DateTimeOffset GetUtcNow() => Now;
	}
}
