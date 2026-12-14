// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     CapturingLoggerTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using System.Diagnostics.CodeAnalysis;

using Microsoft.Extensions.Logging;

namespace UI.Tests.Unit;

public class CapturingLoggerTests
{
	[Fact]
	[SuppressMessage(
		"Performance", "CA1859", Justification = "The test logs through ILogger<T>, as the subjects it stands in for do.")]
	public void Log_RepeatedStateKey_KeepsLastValueAndCapturesEntry()
	{
		// Arrange
		CapturingLogger<CapturingLoggerTests> capturing = new();
		ILogger<CapturingLoggerTests> logger = capturing;
		List<KeyValuePair<string, object?>> state =
		[
			new("Id", "first"),
			new("Id", "last"),
			new("{OriginalFormat}", "Loaded {Id} and {Id}"),
		];

		// Act
		logger.Log(LogLevel.Information, new EventId(1), state, null, (_, _) => "Loaded first and last");

		// Assert
		LogEntry entry = capturing.Entries.Should().ContainSingle().Subject;
		entry.State["Id"].Should().Be("last");
		entry.Template.Should().Be("Loaded {Id} and {Id}");
	}
}
