// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     GetProfileFieldsHandlerTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using Domain.Abstractions;

using UI.Components.Features.Users;
using UI.InMemory;

using TestContext = Xunit.TestContext;

namespace UI.Tests.Unit.Components.Features.Users;

public class GetProfileFieldsHandlerTests
{
	private const string AdaId = "auth0|ada";
	private const string GraceId = "auth0|grace";

	// Ada has all six Profile Fields; Grace has a name and an email only.
	private readonly InMemoryTenant _tenant = new InMemoryTenant()
		.AddUser(AdaId, new ProfileFields("Ada Lovelace", "Ada", "Lovelace", "countess",
			"https://example.com/ada.png", "ada@example.com"))
		.AddUser(new UserSummary(GraceId, "Grace Hopper", "grace@example.com"));

	[Fact]
	public async Task HandleAsync_UserInTenant_ReturnsTheirProfileFields()
	{
		// Arrange
		GetProfileFieldsHandler handler = new(_tenant);
		CancellationToken cancellationToken = TestContext.Current.CancellationToken;

		// Act
		Result<ProfileFields> ada = await handler.HandleAsync(new GetProfileFieldsQuery(AdaId), cancellationToken);
		Result<ProfileFields> grace = await handler.HandleAsync(new GetProfileFieldsQuery(GraceId), cancellationToken);

		// Assert
		ada.Success.Should().BeTrue();
		ada.Value.Should().Be(new ProfileFields("Ada Lovelace", "Ada", "Lovelace", "countess",
			"https://example.com/ada.png", "ada@example.com"));
		grace.Success.Should().BeTrue();
		grace.Value.Should().Be(new ProfileFields("Grace Hopper", null, null, null, null, "grace@example.com"));
	}

	[Theory]
	[InlineData("User.NotFound", "The User wasn't found. They may have been deleted in Auth0.")]
	[InlineData("ManagementApi.RateLimited", "Auth0 is receiving too many requests. Wait a moment and try again.")]
	public async Task HandleAsync_LookupFails_ReturnsThatFailure(string code, string message)
	{
		// Arrange
		_tenant.Fail(ManagementApiCall.GetProfileFields, code);
		GetProfileFieldsHandler handler = new(_tenant);

		// Act
		Result<ProfileFields> result =
			await handler.HandleAsync(new GetProfileFieldsQuery(AdaId), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError(code, message));
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	[InlineData("\t")]
	public async Task HandleAsync_BlankUserId_FailsWithUserIdRequiredWithoutCallingManagementApi(string userId)
	{
		// Arrange
		GetProfileFieldsHandler handler = new(_tenant);

		// Act
		Result<ProfileFields> result =
			await handler.HandleAsync(new GetProfileFieldsQuery(userId), TestContext.Current.CancellationToken);

		// Assert
		result.Failure.Should().BeTrue();
		result.Error.Should().Be(new ResultError("Profile.UserIdRequired", "Choose a User from the Users page."));
		_tenant.Calls.Should().BeEmpty();
	}
}
