// ============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     BlazorCircuitClient.cs
// Company :       mpaulosky
// Author :        Teqslamer
// Solution Name : Blazor-Server
// Project Name :  UI.Tests.Integration
// =============================================

using System.Buffers.Binary;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;

namespace UI.Tests.Integration.Fixtures;

/// <summary>
///   Starts a Blazor Server circuit for a page from its HTML the way <c>blazor.web.js</c> does, over a real WebSocket to
///   the app's <c>/_blazor</c> hub: <c>StartCircuit</c> and then <c>UpdateRootComponents</c>, each carrying the page's
///   persisted component state (if it has any), in the <c>blazorpack</c> (MessagePack) protocol. It lets a test see
///   what a browser would: whether the hub accepts those messages (its inbound message size limit applies to them) and
///   what the circuit renders, without a browser.
/// </summary>
/// <remarks>
///   It writes only the few MessagePack shapes those two calls need and reads only the message type, invocation target
///   and completion result of what comes back.
/// </remarks>
internal sealed partial class BlazorCircuitClient : IAsyncDisposable
{
	private const byte RecordSeparator = 0x1e;

	private const int InvocationMessage = 1;

	private const int CompletionMessage = 3;

	private const int CloseMessage = 7;

	private readonly WebSocket _socket;

	private readonly List<byte> _received = [];

	private BlazorCircuitClient(WebSocket socket) => _socket = socket;

	/// <summary>
	///   Connects to the app's <c>/_blazor</c> hub and completes the <c>blazorpack</c> handshake.
	/// </summary>
	/// <param name="server">The app's test server.</param>
	/// <param name="configureRequest">Adds the headers that sign the caller in, as a browser's cookie would.</param>
	/// <param name="cancellationToken">Cancels the connection.</param>
	/// <returns>The connected client.</returns>
	public static async Task<BlazorCircuitClient> ConnectAsync(TestServer server,
		Action<IHeaderDictionary> configureRequest, CancellationToken cancellationToken)
	{
		WebSocketClient webSocketClient = server.CreateWebSocketClient();
		webSocketClient.ConfigureRequest = request => configureRequest(request.Headers);
		WebSocket socket = await webSocketClient
			.ConnectAsync(new Uri(server.BaseAddress, "_blazor"), cancellationToken).ConfigureAwait(false);

		BlazorCircuitClient client = new(socket);
		byte[] handshake = [.. """{"protocol":"blazorpack","version":1}"""u8, RecordSeparator];
		await socket.SendAsync(handshake, WebSocketMessageType.Binary, true, cancellationToken).ConfigureAwait(false);
		await client.ReadHandshakeResponseAsync(cancellationToken).ConfigureAwait(false);

		return client;
	}

	/// <summary>
	///   Starts a circuit for the page's <paramref name="html" /> as <c>blazor.web.js</c> does, and waits for the
	///   hub's answer to <c>StartCircuit</c>.
	/// </summary>
	/// <param name="baseUri">The app's base URI.</param>
	/// <param name="pageUri">The page's URI.</param>
	/// <param name="html">The page's HTML, holding its server component markers and any persisted state.</param>
	/// <param name="cancellationToken">Cancels the wait.</param>
	/// <returns>The circuit's ID, or <see langword="null" /> when the hub refused to start one.</returns>
	/// <exception cref="InvalidOperationException">
	///   The hub closed the connection instead, as it does with a message over its inbound size limit.
	/// </exception>
	public async Task<string?> StartCircuitAsync(Uri baseUri, Uri pageUri, string html,
		CancellationToken cancellationToken)
	{
		string applicationState = PersistedState(html);
		await SendInvocationAsync("1", "StartCircuit",
			[baseUri.AbsoluteUri, pageUri.AbsoluteUri, "[]", applicationState], cancellationToken).ConfigureAwait(false);

		while (true)
		{
			HubMessage message = await ReadMessageAsync(cancellationToken).ConfigureAwait(false);
			switch (message.Type)
			{
				case CompletionMessage:
					return message.Result;
				case CloseMessage:
					throw new InvalidOperationException(
						$"The hub closed the connection instead of starting a circuit: {message.Result}");
			}
		}
	}

	/// <summary>
	///   Adds the page's server root components to the circuit, with any persisted state, as <c>blazor.web.js</c> does on
	///   the first update after <c>StartCircuit</c>.
	/// </summary>
	/// <param name="html">The page's HTML.</param>
	/// <param name="cancellationToken">Cancels the send.</param>
	/// <returns>A task that completes once the message is sent.</returns>
	public Task AddRootComponentsAsync(string html, CancellationToken cancellationToken)
	{
		List<object> operations = [];
		foreach ((Match marker, int index) in ServerMarker().Matches(html).Select((marker, index) => (marker, index)))
		{
			using JsonDocument markerJson = JsonDocument.Parse(marker.Groups["marker"].Value);
			operations.Add(new { type = "add", ssrComponentId = index, marker = markerJson.RootElement.Clone() });
		}

		return SendInvocationAsync(null, "UpdateRootComponents",
			[JsonSerializer.Serialize(new { batchId = 1, operations }), PersistedState(html)], cancellationToken);
	}

	/// <summary>
	///   Waits for a render batch whose UTF-8 bytes hold <paramref name="text" />.
	/// </summary>
	/// <param name="text">Text the batch must hold, such as a value shown in the page.</param>
	/// <param name="cancellationToken">Cancels the wait.</param>
	/// <returns>A task that completes once such a batch arrives.</returns>
	/// <exception cref="InvalidOperationException">The hub closed the connection first.</exception>
	public async Task WaitForRenderBatchHoldingAsync(string text, CancellationToken cancellationToken)
	{
		byte[] expected = Encoding.UTF8.GetBytes(text);
		while (true)
		{
			HubMessage message = await ReadMessageAsync(cancellationToken).ConfigureAwait(false);
			if (message.Type == CloseMessage)
			{
				throw new InvalidOperationException($"The hub closed the connection: {message.Result}");
			}

			if (message.Type == InvocationMessage && message.Target == "JS.RenderBatch" &&
				message.Payload.AsSpan().IndexOf(expected) >= 0)
			{
				return;
			}
		}
	}

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		if (_socket.State == WebSocketState.Open)
		{
			try
			{
				await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None)
					.ConfigureAwait(false);
			}
			catch (WebSocketException)
			{
				// The server already went away; there's nothing left to close.
			}
		}

		_socket.Dispose();
	}

	private static string PersistedState(string html)
	{
		Match state = PersistedStateComment().Match(html);

		return state.Success ? state.Groups["state"].Value : "";
	}

	private async Task SendInvocationAsync(string? invocationId, string target, IReadOnlyList<string> arguments,
		CancellationToken cancellationToken)
	{
		// [type, headers, invocationId, target, arguments, streamIds]
		List<byte> body = [0x96, InvocationMessage, 0x80];
		if (invocationId is null)
		{
			body.Add(0xc0);
		}
		else
		{
			WriteString(body, invocationId);
		}

		WriteString(body, target);
		body.Add((byte)(0x90 | arguments.Count));
		foreach (string argument in arguments)
		{
			WriteString(body, argument);
		}

		body.Add(0x90);

		List<byte> frame = [];
		for (uint length = (uint)body.Count; ; length >>= 7)
		{
			byte next = (byte)(length & 0x7f);
			if (length >> 7 == 0)
			{
				frame.Add(next);

				break;
			}

			frame.Add((byte)(next | 0x80));
		}

		frame.AddRange(body);
		await _socket.SendAsync(frame.ToArray(), WebSocketMessageType.Binary, true, cancellationToken)
			.ConfigureAwait(false);
	}

	private static void WriteString(List<byte> body, string value)
	{
		byte[] bytes = Encoding.UTF8.GetBytes(value);
		Span<byte> length = stackalloc byte[4];
		switch (bytes.Length)
		{
			case < 32:
				body.Add((byte)(0xa0 | bytes.Length));

				break;
			case < 256:
				body.Add(0xd9);
				body.Add((byte)bytes.Length);

				break;
			case < 65536:
				body.Add(0xda);
				BinaryPrimitives.WriteUInt16BigEndian(length, (ushort)bytes.Length);
				body.AddRange(length[..2]);

				break;
			default:
				body.Add(0xdb);
				BinaryPrimitives.WriteUInt32BigEndian(length, (uint)bytes.Length);
				body.AddRange(length);

				break;
		}

		body.AddRange(bytes);
	}

	private async Task ReadHandshakeResponseAsync(CancellationToken cancellationToken)
	{
		while (_received.IndexOf(RecordSeparator) < 0)
		{
			await ReceiveAsync(cancellationToken).ConfigureAwait(false);
		}

		int end = _received.IndexOf(RecordSeparator);
		string response = Encoding.UTF8.GetString([.. _received.GetRange(0, end)]);
		_received.RemoveRange(0, end + 1);
		if (response != "{}")
		{
			throw new InvalidOperationException($"The hub refused the handshake: {response}");
		}
	}

	private async Task<HubMessage> ReadMessageAsync(CancellationToken cancellationToken)
	{
		while (true)
		{
			if (TryTakeFrame(out byte[]? payload))
			{
				return HubMessage.Parse(payload);
			}

			if (!await ReceiveAsync(cancellationToken).ConfigureAwait(false))
			{
				return new HubMessage(CloseMessage, null, "The connection closed.", []);
			}
		}
	}

	private bool TryTakeFrame(out byte[] payload)
	{
		payload = [];
		int length = 0;
		int shift = 0;
		int index = 0;
		while (true)
		{
			if (index >= _received.Count)
			{
				return false;
			}

			byte next = _received[index++];
			length |= (next & 0x7f) << shift;
			shift += 7;
			if ((next & 0x80) == 0)
			{
				break;
			}
		}

		if (_received.Count - index < length)
		{
			return false;
		}

		payload = [.. _received.GetRange(index, length)];
		_received.RemoveRange(0, index + length);

		return true;
	}

	private async Task<bool> ReceiveAsync(CancellationToken cancellationToken)
	{
		byte[] buffer = new byte[16 * 1024];
		WebSocketReceiveResult result =
			await _socket.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);
		if (result.MessageType == WebSocketMessageType.Close)
		{
			return false;
		}

		_received.AddRange(buffer.AsSpan(0, result.Count));

		return true;
	}

	[GeneratedRegex(@"<!--Blazor-Server-Component-State:(?<state>[a-zA-Z0-9+/=]+)-->")]
	private static partial Regex PersistedStateComment();

	[GeneratedRegex("""<!--Blazor:(?<marker>\{"type":"server".*?\})-->""")]
	private static partial Regex ServerMarker();

	// What the client reads of a hub message: its type, an invocation's target, and a completion's string result or a
	// close message's error.
	private sealed record HubMessage(int Type, string? Target, string? Result, byte[] Payload)
	{
		public static HubMessage Parse(byte[] payload)
		{
			MessagePackReader reader = new(payload);
			reader.ReadArrayHeader();
			int type = reader.ReadByte();

			return type switch
			{
				// [1, headers, invocationId, target, arguments, ...]
				InvocationMessage => new HubMessage(type, ReadInvocationTarget(reader), null, payload),

				// [3, headers, invocationId, resultKind, result?]
				CompletionMessage => new HubMessage(type, null, ReadCompletionResult(reader), payload),

				// [7, error, allowReconnect]
				CloseMessage => new HubMessage(type, null, reader.ReadNilOrString(), payload),
				_ => new HubMessage(type, null, null, payload),
			};
		}

		private static string? ReadInvocationTarget(MessagePackReader reader)
		{
			reader.SkipEmptyMap();
			reader.ReadNilOrString();

			return reader.ReadNilOrString();
		}

		private static string? ReadCompletionResult(MessagePackReader reader)
		{
			reader.SkipEmptyMap();
			reader.ReadNilOrString();
			int resultKind = reader.ReadByte();

			// 1 is an error, 2 is no result and 3 is a result.
			return resultKind is 1 or 3 ? reader.ReadNilOrString() : null;
		}
	}

	private sealed class MessagePackReader(byte[] bytes)
	{
		private int _position;

		public int ReadByte() => bytes[_position++];

		public void ReadArrayHeader() => _position++;

		public void SkipEmptyMap()
		{
			if (bytes[_position++] != 0x80)
			{
				throw new InvalidOperationException("Hub message headers aren't supported.");
			}
		}

		public string? ReadNilOrString()
		{
			byte marker = bytes[_position++];
			int length = marker switch
			{
				0xc0 => -1,
				>= 0xa0 and <= 0xbf => marker & 0x1f,
				0xd9 => bytes[_position++],
				0xda => BinaryPrimitives.ReadUInt16BigEndian(Take(2)),
				0xdb => (int)BinaryPrimitives.ReadUInt32BigEndian(Take(4)),
				_ => throw new InvalidOperationException($"Expected a string, found 0x{marker:x2}."),
			};
			if (length < 0)
			{
				return null;
			}

			return Encoding.UTF8.GetString(Take(length));
		}

		private ReadOnlySpan<byte> Take(int count)
		{
			ReadOnlySpan<byte> span = bytes.AsSpan(_position, count);
			_position += count;

			return span;
		}
	}
}
