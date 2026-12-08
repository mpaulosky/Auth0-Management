// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminSessionValidatorTests.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Unit
// =============================================

using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

using Domain.Abstractions;
using Domain.Constants;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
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

	private static readonly TimeSpan s_interval = TimeSpan.FromMinutes(10);
	private static readonly DateTimeOffset s_now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

	private readonly IManagementApi _managementApi = Substitute.For<IManagementApi>();
	private readonly IAuthenticationService _authenticationService = Substitute.For<IAuthenticationService>();
	private readonly SettableTimeProvider _timeProvider = new(s_now);
	private readonly AdminRemovals _removals;

	public AdminSessionValidatorTests()
	{
		_removals = new AdminRemovals(_timeProvider);
	}

	public static TheoryData<string> OtherFailures => new()
	{
		ManagementApiErrors.RateLimited,
		ManagementApiErrors.Unavailable,
		ManagementApiErrors.RoleNotFound,
	};

	[Theory]
	[InlineData("Roles without Admin")]
	[InlineData("User deleted from the Tenant")]
	[InlineData("no NameIdentifier claim")]
	public async Task ValidatePrincipalAsync_AdminNoLongerHoldsAdminRoleInTenant_RejectsPrincipalAndSignsOut(
		string scenario)
	{
		// Arrange
		ClaimsPrincipal principal = CookieAdmin();
		switch (scenario)
		{
			case "Roles without Admin":
				SetUserRoles(new RoleSummary("rol_viewer", "Viewer"));
				break;
			case "User deleted from the Tenant":
				SetFailure(ManagementApiErrors.UserNotFound);
				break;
			default:
				principal = CookieAdmin(withNameIdentifier: false);
				SetAdminStillMember();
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
		await _managementApi.Received(1).ListUserRolesAsync(AdminUserId, Arg.Any<CancellationToken>());
		await _authenticationService.DidNotReceiveWithAnyArgs()
			.SignOutAsync(default!, default, default);
	}

	[Theory]
	[InlineData(-1, 1)]
	[InlineData(0, 2)]
	public async Task ValidatePrincipalAsync_SecondRequest_CallsManagementApiOnlyOncePerInterval(
		int secondsFromInterval, int expectedChecks)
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
		await _managementApi.Received(expectedChecks)
			.ListUserRolesAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
		await _authenticationService.DidNotReceiveWithAnyArgs()
			.SignOutAsync(default!, default, default);
	}

	[Fact]
	public async Task ValidatePrincipalAsync_OldAdminTicketReplayedAfterNewSignIn_RejectsWithoutCallingManagementApi()
	{
		// Arrange
		SetAdminStillMember();
		AdminSessionValidator validator = CreateValidator();
		AuthenticationProperties oldProperties = new();
		RecordIssueTime(oldProperties, s_now);
		await validator.SigningInAsync(SigningInContext(CookieAdmin(), oldProperties));
		AuthenticationTicket oldTicket = new(CookieAdmin(), oldProperties,
			CookieAuthenticationDefaults.AuthenticationScheme);
		RememberRemovalAt(s_now + TimeSpan.FromMinutes(1));
		_timeProvider.Now = s_now + TimeSpan.FromMinutes(2);
		AuthenticationProperties newProperties = new();
		RecordIssueTime(newProperties, s_now + TimeSpan.FromMinutes(2));
		await validator.SigningInAsync(SigningInContext(CookieViewer(), newProperties));
		_timeProvider.Now = s_now + TimeSpan.FromMinutes(3);
		CookieValidatePrincipalContext replay = ValidateContext(oldTicket);

		// Act
		await validator.ValidatePrincipalAsync(replay);

		// Assert
		replay.Principal.Should().BeNull();
		await _authenticationService.Received(1).SignOutAsync(replay.HttpContext,
			CookieAuthenticationDefaults.AuthenticationScheme, Arg.Any<AuthenticationProperties?>());
		_managementApi.ReceivedCalls().Should().BeEmpty();
	}

	[Theory]
	[InlineData("no recorded sign-in")]
	[InlineData("recorded sign-in that doesn't parse")]
	[InlineData("signed in before the removal")]
	[InlineData("signed in at the removal")]
	[InlineData("signed in again, then removed again")]
	public async Task ValidatePrincipalAsync_RemovalRemembered_RejectsWithoutCallingManagementApi(string scenario)
	{
		// Arrange
		SetAdminStillMember();
		AuthenticationProperties properties = new();
		properties.Items[AdminSessionValidator.LastCheckItemKey] = s_now.ToString("O", CultureInfo.InvariantCulture);
		switch (scenario)
		{
			case "no recorded sign-in":
				RememberRemovalAt(s_now);
				break;
			case "recorded sign-in that doesn't parse":
				RememberRemovalAt(s_now);
				properties.Items[AdminSessionValidator.SignedInItemKey] = "not a time";
				break;
			case "signed in before the removal":
				RecordSignIn(properties, s_now - TimeSpan.FromMinutes(5));
				RememberRemovalAt(s_now - TimeSpan.FromMinutes(1));
				break;
			case "signed in at the removal":
				RecordSignIn(properties, s_now - TimeSpan.FromMinutes(1));
				RememberRemovalAt(s_now - TimeSpan.FromMinutes(1));
				break;
			default:
				RememberRemovalAt(s_now - TimeSpan.FromMinutes(5));
				RecordSignIn(properties, s_now - TimeSpan.FromMinutes(3));
				RememberRemovalAt(s_now - TimeSpan.FromMinutes(1));
				break;
		}

		_timeProvider.Now = s_now;
		CookieValidatePrincipalContext context = ValidateContext(new AuthenticationTicket(CookieAdmin(), properties,
			CookieAuthenticationDefaults.AuthenticationScheme));

		// Act
		await CreateValidator().ValidatePrincipalAsync(context);

		// Assert
		context.Principal.Should().BeNull(scenario);
		await _authenticationService.Received(1).SignOutAsync(context.HttpContext,
			CookieAuthenticationDefaults.AuthenticationScheme, Arg.Any<AuthenticationProperties?>());
		_managementApi.ReceivedCalls().Should().BeEmpty(scenario);
	}

	[Theory]
	[InlineData("issued before the removal", -1)]
	[InlineData("issued at the removal", 0)]
	public async Task ValidatePrincipalAsync_SignInIssuedBeforeRemovalCompletedAfter_RejectsWithoutCallingManagementApi(
		string scenario, int minutesFromRemoval)
	{
		// Arrange
		SetAdminStillMember();
		AdminSessionValidator validator = CreateValidator();
		DateTimeOffset removal = s_now + TimeSpan.FromMinutes(1);
		AuthenticationProperties properties = new();
		TokenValidatedContext tokenValidated = TokenValidatedContext(properties,
			IdToken(removal + TimeSpan.FromMinutes(minutesFromRemoval)));
		await validator.TokenValidatedAsync(tokenValidated);
		RememberRemovalAt(removal);
		_timeProvider.Now = removal + TimeSpan.FromMinutes(1);
		await validator.SigningInAsync(SigningInContext(CookieAdmin(), properties));
		_timeProvider.Now = removal + TimeSpan.FromMinutes(2);
		CookieValidatePrincipalContext context = ValidateContext(new AuthenticationTicket(CookieAdmin(), properties,
			CookieAuthenticationDefaults.AuthenticationScheme));

		// Act
		await validator.ValidatePrincipalAsync(context);

		// Assert
		context.Principal.Should().BeNull(scenario);
		await _authenticationService.Received(1).SignOutAsync(context.HttpContext,
			CookieAuthenticationDefaults.AuthenticationScheme, Arg.Any<AuthenticationProperties?>());
		_managementApi.ReceivedCalls().Should().BeEmpty(scenario);
	}

	[Theory]
	[InlineData("as issued")]
	[InlineData("renewed later")]
	public async Task ValidatePrincipalAsync_SignedInAfterRemoval_KeepsPrincipalWithoutCallingManagementApi(
		string scenario)
	{
		// Arrange
		SetAdminStillMember();
		AdminSessionValidator validator = CreateValidator();
		RememberRemovalAt(s_now);
		_timeProvider.Now = s_now + TimeSpan.FromMinutes(1);
		AuthenticationProperties properties = new() { IssuedUtc = _timeProvider.Now };
		RecordIssueTime(properties, _timeProvider.Now);
		await validator.SigningInAsync(SigningInContext(CookieAdmin(), properties));
		if (scenario == "renewed later")
		{
			// As the cookie handler renews a ticket: a new IssuedUtc, and the Items copied unchanged.
			properties = new AuthenticationProperties(new Dictionary<string, string?>(properties.Items))
			{
				IssuedUtc = s_now + TimeSpan.FromMinutes(4),
			};
		}

		_timeProvider.Now = s_now + TimeSpan.FromMinutes(5);
		ClaimsPrincipal principal = CookieAdmin();
		CookieValidatePrincipalContext context = ValidateContext(new AuthenticationTicket(principal, properties,
			CookieAuthenticationDefaults.AuthenticationScheme));

		// Act
		await validator.ValidatePrincipalAsync(context);

		// Assert
		context.Principal.Should().BeSameAs(principal, scenario);
		_managementApi.ReceivedCalls().Should().BeEmpty(scenario);
		await _authenticationService.DidNotReceiveWithAnyArgs()
			.SignOutAsync(default!, default, default);
	}

	[Fact]
	public async Task ValidatePrincipalAsync_TicketRenewedAfterConcurrentRemoval_RejectsWithoutCallingManagementApi()
	{
		// Arrange
		SetAdminStillMember();
		_managementApi.When(api => api.ListUserRolesAsync(AdminUserId, Arg.Any<CancellationToken>())).Do(_ =>
		{
			// An open circuit or another request removes the User while this check waits on the Management API.
			RememberRemovalAt(s_now + TimeSpan.FromMinutes(1));
		});
		AuthenticationProperties properties = new() { IssuedUtc = s_now - TimeSpan.FromHours(1) };
		RecordSignIn(properties, s_now - TimeSpan.FromHours(1));
		properties.Items[AdminSessionValidator.LastCheckItemKey] =
			(s_now - s_interval).ToString("O", CultureInfo.InvariantCulture);
		ClaimsPrincipal principal = CookieAdmin();
		AdminSessionValidator validator = CreateValidator();
		CookieValidatePrincipalContext first = ValidateContext(new AuthenticationTicket(principal, properties,
			CookieAuthenticationDefaults.AuthenticationScheme));
		await validator.ValidatePrincipalAsync(first);
		_managementApi.ClearReceivedCalls();

		// As the cookie handler renews the first request's ticket: a new IssuedUtc, and the Items copied unchanged.
		AuthenticationProperties renewed = new(new Dictionary<string, string?>(first.Properties.Items))
		{
			IssuedUtc = s_now + TimeSpan.FromMinutes(2),
		};
		_timeProvider.Now = s_now + TimeSpan.FromMinutes(3);
		CookieValidatePrincipalContext replay = ValidateContext(new AuthenticationTicket(CookieAdmin(), renewed,
			CookieAuthenticationDefaults.AuthenticationScheme));

		// Act
		await validator.ValidatePrincipalAsync(replay);

		// Assert
		first.Principal.Should().BeSameAs(principal);
		first.ShouldRenew.Should().BeTrue();
		replay.Principal.Should().BeNull();
		await _authenticationService.Received(1).SignOutAsync(replay.HttpContext,
			CookieAuthenticationDefaults.AuthenticationScheme, Arg.Any<AuthenticationProperties?>());
		_managementApi.ReceivedCalls().Should().BeEmpty();
	}

	[Fact]
	public async Task ValidatePrincipalAsync_SameTicketAfterRequestTimeRemoval_RejectsWithoutCallingManagementApi()
	{
		// Arrange
		SetUserRoles(new RoleSummary("rol_viewer", "Viewer"));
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

	[Theory]
	[InlineData(" ")]
	[InlineData("\t")]
	public async Task ValidatePrincipalAsync_AdminWithBlankIdentifier_RejectsWithoutRememberingRemoval(string userId)
	{
		// Arrange
		ClaimsPrincipal principal = new(new ClaimsIdentity(
			[
				new Claim(ClaimTypes.NameIdentifier, userId),
				new Claim(Auth0Options.DefaultRoleClaimType, ApplicationConstants.AdminRole),
			],
			CookieAuthenticationDefaults.AuthenticationScheme));
		CookieValidatePrincipalContext context = ValidateContext(new AuthenticationTicket(principal,
			CookieAuthenticationDefaults.AuthenticationScheme));

		// Act
		await CreateValidator().ValidatePrincipalAsync(context);

		// Assert
		context.Principal.Should().BeNull();
		await _authenticationService.Received(1).SignOutAsync(context.HttpContext,
			CookieAuthenticationDefaults.AuthenticationScheme, Arg.Any<AuthenticationProperties?>());
		_managementApi.ReceivedCalls().Should().BeEmpty();
		_removals.Contains(userId).Should().BeFalse();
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

	[Fact]
	public async Task ValidatePrincipalAsync_ManagementApiForbidden_RejectsPrincipalAndSignsOut()
	{
		// Arrange
		SetFailure(ManagementApiErrors.Forbidden);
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
	public async Task ValidatePrincipalAsync_ManagementApiFailsOtherwise_KeepsPrincipalAndRecordsCheck(string code)
	{
		// Arrange
		SetFailure(code);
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
	public async Task SigningInAsync_RemovalRemembered_KeepsRemovalAndRecordsSignInAndCheck()
	{
		// Arrange
		RememberRemovalAt(s_now - TimeSpan.FromMinutes(1));
		_timeProvider.Now = s_now;
		AuthenticationProperties properties = new();
		RecordIssueTime(properties, s_now);
		CookieSigningInContext context = SigningInContext(CookieAdmin(), properties);

		// Act
		await CreateValidator().SigningInAsync(context);

		// Assert
		_removals.Contains(AdminUserId).Should().BeTrue();
		RecordedSignIn(properties).Should().Be(s_now);
		RecordedCheck(properties).Should().Be(s_now);
	}

	[Theory]
	[InlineData("issued before now", -120, -120)]
	[InlineData("issued after now, Auth0's clock ahead", 30, 0)]
	public async Task SigningInAsync_IdTokenIssueTimeRecorded_RecordsItAsSignInAndCheck(string scenario,
		int issuedSecondsFromNow, int expectedSecondsFromNow)
	{
		// Arrange
		_timeProvider.Now = s_now;
		AuthenticationProperties properties = new();
		RecordIssueTime(properties, s_now + TimeSpan.FromSeconds(issuedSecondsFromNow));
		CookieSigningInContext context = SigningInContext(CookieAdmin(), properties);
		DateTimeOffset expected = s_now + TimeSpan.FromSeconds(expectedSecondsFromNow);

		// Act
		await CreateValidator().SigningInAsync(context);

		// Assert
		RecordedSignIn(properties).Should().Be(expected, scenario);
		RecordedCheck(properties).Should().Be(expected, scenario);
		properties.Items.Should().NotContainKey(AdminSessionValidator.IdTokenIssuedItemKey, scenario);
	}

	[Theory]
	[InlineData("no issue time")]
	[InlineData("issue time that doesn't parse")]
	public async Task SigningInAsync_IdTokenIssueTimeMissingOrUnreadable_RecordsNoSignInOrCheck(string scenario)
	{
		// Arrange
		_timeProvider.Now = s_now;
		AuthenticationProperties properties = new();
		if (scenario == "issue time that doesn't parse")
		{
			properties.Items[AdminSessionValidator.IdTokenIssuedItemKey] = "not a time";
		}

		CookieSigningInContext context = SigningInContext(CookieAdmin(), properties);

		// Act
		await CreateValidator().SigningInAsync(context);

		// Assert
		properties.Items.Should().NotContainKey(AdminSessionValidator.SignedInItemKey, scenario);
		properties.Items.Should().NotContainKey(AdminSessionValidator.LastCheckItemKey, scenario);
	}

	[Theory]
	[InlineData("token with iat")]
	[InlineData("token without iat")]
	[InlineData("no security token")]
	[InlineData("iat that is not a number")]
	[InlineData("iat out of range")]
	public async Task TokenValidatedAsync_IdToken_RecordsOnlyItsIssueTime(string scenario)
	{
		// Arrange
		DateTimeOffset issuedAt = s_now - TimeSpan.FromSeconds(5);
		AuthenticationProperties properties = new();
		JwtSecurityToken? token = scenario switch
		{
			"token with iat" => IdToken(issuedAt),
			"token without iat" => IdToken(null),
			"iat that is not a number" => IdToken("soon", ClaimValueTypes.String),
			// One second past the latest time DateTimeOffset can hold.
			"iat out of range" => IdToken(
				(DateTimeOffset.MaxValue.ToUnixTimeSeconds() + 1).ToString(CultureInfo.InvariantCulture),
				ClaimValueTypes.Integer64),
			_ => null,
		};
		TokenValidatedContext context = TokenValidatedContext(properties, token);

		// Act
		await CreateValidator().TokenValidatedAsync(context);

		// Assert
		if (scenario == "token with iat")
		{
			properties.Items.Should().ContainSingle(scenario).Which.Should().Be(
				new KeyValuePair<string, string?>(AdminSessionValidator.IdTokenIssuedItemKey,
					issuedAt.ToString("O", CultureInfo.InvariantCulture)));
		}
		else
		{
			properties.Items.Should().BeEmpty(scenario);
		}
	}

	private static DateTimeOffset? RecordedCheck(AuthenticationProperties properties)
	{
		return RecordedTime(properties, AdminSessionValidator.LastCheckItemKey);
	}

	private static DateTimeOffset? RecordedSignIn(AuthenticationProperties properties)
	{
		return RecordedTime(properties, AdminSessionValidator.SignedInItemKey);
	}

	private static DateTimeOffset? RecordedTime(AuthenticationProperties properties, string key)
	{
		return properties.Items.TryGetValue(key, out string? value) && value is not null
			? DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
			: null;
	}

	private static void RecordSignIn(AuthenticationProperties properties, DateTimeOffset time)
	{
		properties.Items[AdminSessionValidator.SignedInItemKey] = time.ToString("O", CultureInfo.InvariantCulture);
	}

	private static void RecordIssueTime(AuthenticationProperties properties, DateTimeOffset time)
	{
		properties.Items[AdminSessionValidator.IdTokenIssuedItemKey] = time.ToString("O", CultureInfo.InvariantCulture);
	}

	// An ID token as the OIDC handler validated it: only the claims the validator reads matter.
	private static JwtSecurityToken IdToken(DateTimeOffset? issuedAt)
	{
		List<Claim> claims = [new Claim(JwtRegisteredClaimNames.Sub, AdminUserId)];
		if (issuedAt is { } iat)
		{
			claims.Add(new Claim(JwtRegisteredClaimNames.Iat,
				iat.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64));
		}

		return new JwtSecurityToken(new JwtHeader(), new JwtPayload(claims));
	}

	// An iat exactly as the token carries it, readable or not.
	private static JwtSecurityToken IdToken(string issuedAt, string valueType)
	{
		return new JwtSecurityToken(new JwtHeader(), new JwtPayload(
		[
			new Claim(JwtRegisteredClaimNames.Sub, AdminUserId),
			new Claim(JwtRegisteredClaimNames.Iat, issuedAt, valueType),
		]));
	}

	private TokenValidatedContext TokenValidatedContext(AuthenticationProperties properties, JwtSecurityToken? token)
	{
		TokenValidatedContext context = new(CreateHttpContext(),
			new AuthenticationScheme("Auth0", null, typeof(OpenIdConnectHandler)), new OpenIdConnectOptions(),
			CookieAdmin(), properties);
		if (token is not null)
		{
			context.SecurityToken = token;
		}

		return context;
	}

	// Moves the clock to the time of the removal, as the removal is recorded at the clock's current time.
	private void RememberRemovalAt(DateTimeOffset time)
	{
		_timeProvider.Now = time;
		_removals.Remember(AdminUserId);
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

	// The same User after a sign-in that brought Roles without Admin.
	private static ClaimsPrincipal CookieViewer()
	{
		return new ClaimsPrincipal(new ClaimsIdentity(
			[
				new Claim(ClaimTypes.NameIdentifier, AdminUserId),
				new Claim(Auth0Options.DefaultRoleClaimType, "Viewer"),
			],
			CookieAuthenticationDefaults.AuthenticationScheme));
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

	private CookieSigningInContext SigningInContext(ClaimsPrincipal principal, AuthenticationProperties properties)
	{
		return new CookieSigningInContext(CreateHttpContext(), CookieScheme(), new CookieAuthenticationOptions(),
			principal, properties, new CookieOptions());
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
		SetUserRoles(new RoleSummary("rol_admin", ApplicationConstants.AdminRole));
	}

	private void SetUserRoles(params RoleSummary[] roles)
	{
		_managementApi.ListUserRolesAsync(AdminUserId, Arg.Any<CancellationToken>())
			.Returns(Result.Ok<IReadOnlyList<RoleSummary>>(roles));
	}

	private void SetFailure(string code)
	{
		_managementApi.ListUserRolesAsync(AdminUserId, Arg.Any<CancellationToken>())
			.Returns(Result.Fail<IReadOnlyList<RoleSummary>>(code, "a failure message from the boundary"));
	}

	// The repo has no FakeTimeProvider package, so the clock is a TimeProvider whose time a test sets.
	private sealed class SettableTimeProvider(DateTimeOffset now) : TimeProvider
	{
		public DateTimeOffset Now { get; set; } = now;

		public override DateTimeOffset GetUtcNow() => Now;
	}
}
