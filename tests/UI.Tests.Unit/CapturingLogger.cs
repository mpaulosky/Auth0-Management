// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     CapturingLogger.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Unit
// =============================================

using System.Collections.Concurrent;

using Microsoft.Extensions.Logging;

namespace UI.Tests.Unit;

/// <summary>
///   A logger that keeps every entry, so a test can check what its subject logged: the level, that the message
///   carries a failure's code and no user data or secrets, the structured state, the exception and the template.
/// </summary>
/// <remarks>
///   One shared logger records everything any test reads, so each test class needn't keep its own copy that
///   records a different part of a log call. Entries go into a concurrent queue, as a subject may log from
///   several callers at once.
/// </remarks>
internal sealed class CapturingLogger<T> : ILogger<T>
{
	private const string OriginalFormatKey = "{OriginalFormat}";

	public ConcurrentQueue<LogEntry> Entries { get; } = new();

	public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

	public bool IsEnabled(LogLevel logLevel) => true;

	public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
		Func<TState, Exception?, string> formatter)
	{
		// A state may repeat a key; the last value wins, so the test fails on its own assertion, not in the logger.
		Dictionary<string, object?> pairs = new(StringComparer.Ordinal);
		if (state is IEnumerable<KeyValuePair<string, object?>> values)
		{
			foreach (KeyValuePair<string, object?> pair in values)
			{
				pairs[pair.Key] = pair.Value;
			}
		}

		string? template = pairs.TryGetValue(OriginalFormatKey, out object? format) ? format as string : null;

		Entries.Enqueue(new LogEntry(logLevel, $"{formatter(state, exception)} {exception}", pairs, exception,
			template));
	}
}

/// <summary>One call to a <see cref="CapturingLogger{T}" />.</summary>
/// <param name="Level">The entry's level.</param>
/// <param name="Message">
///   The formatted message followed by the exception's text, so a check that no secret was logged also sees what the
///   exception would have written.
/// </param>
/// <param name="State">
///   The state's key/value pairs, with ordinal keys; empty when the state has none. A key the state repeats holds its
///   last value.
/// </param>
/// <param name="Exception">The exception logged with the entry, if any.</param>
/// <param name="Template">
///   The state's <c>{OriginalFormat}</c> value, so a test can check the entry was logged through a template; null when
///   the state has none.
/// </param>
internal sealed record LogEntry(
	LogLevel Level,
	string Message,
	IReadOnlyDictionary<string, object?> State,
	Exception? Exception,
	string? Template);
