// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     AdminRemovalsTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using UI.Components.Features.Users;

namespace UI.Tests.Unit.Components.Features.Users;

public class AdminRemovalsTests
{
	private const string UserId = "auth0|ada";

	private static readonly DateTimeOffset s_now = new(2026, 7, 1, 12, 0, 0, TimeSpan.Zero);

	[Fact]
	public void Remember_EarlierTimeAfterLaterRemoval_KeepsLaterRemoval()
	{
		// Arrange
		SettableTimeProvider timeProvider = new(s_now);
		AdminRemovals removals = new(timeProvider);
		removals.Remember(UserId);
		timeProvider.Now = s_now - TimeSpan.FromMinutes(5);

		// Act
		removals.Remember(UserId);

		// Assert
		removals.IsRemovedSince(UserId, s_now).Should().BeTrue();
	}

	private sealed class SettableTimeProvider(DateTimeOffset now) : TimeProvider
	{
		public DateTimeOffset Now { get; set; } = now;

		public override DateTimeOffset GetUtcNow() => Now;
	}
}
