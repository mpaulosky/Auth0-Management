// =============================================
// Copyright (c) 2026. All rights reserved.
// File Name :     BlazorCircuitClientTests.cs
// Company :       mpaulosky
// Author :        mpaulosky
// Solution Name : Auth0Management
// Project Name :  UI.Tests.Integration
// =============================================

using System.Net.WebSockets;
using System.Text;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;

namespace UI.Tests.Integration.Fixtures;

/// <summary>
///   The circuit client against a scripted hub rather than the app, so a test can choose exactly what the hub answers.
/// </summary>
public class BlazorCircuitClientTests
{
	private const byte RecordSeparator = 0x1e;

	private const string HubError = "The scripted hub refused the circuit.";

	[Fact]
	public async Task StartCircuitAsync_HubCompletesWithError_ThrowsWithTheErrorText()
	{
		// Arrange
		using CancellationTokenSource timeout =
			CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
		timeout.CancelAfter(TimeSpan.FromSeconds(10));
		using IHost host = await StartScriptedHubAsync(ErrorCompletion("1", HubError), timeout.Token);
		TestServer server = host.GetTestServer();
		await using BlazorCircuitClient circuit =
			await BlazorCircuitClient.ConnectAsync(server, _ => { }, timeout.Token);

		// Act
		Func<Task> startCircuit = () =>
			circuit.StartCircuitAsync(server.BaseAddress, new Uri(server.BaseAddress, "admin/users"), timeout.Token);

		// Assert
		await startCircuit.Should().ThrowExactlyAsync<InvalidOperationException>().WithMessage($"*{HubError}*");
		timeout.IsCancellationRequested.Should().BeFalse("the client throws as soon as the hub answers");
	}

	// A hub that completes the blazorpack handshake, reads one invocation and answers it with the given frame, then
	// waits for the client to close.
	private static async Task<IHost> StartScriptedHubAsync(byte[] answer, CancellationToken cancellationToken)
	{
		IHost host = new HostBuilder()
			.ConfigureWebHost(web => web.UseTestServer().Configure(app =>
			{
				app.UseWebSockets();
				app.Run(async context =>
				{
					if (context.Request.Path != "/_blazor" || !context.WebSockets.IsWebSocketRequest)
					{
						context.Response.StatusCode = StatusCodes.Status404NotFound;

						return;
					}

					CancellationToken aborted = context.RequestAborted;
					using WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();
					byte[] buffer = new byte[16 * 1024];

					// The handshake ends with a record separator, and the client waits for the answer before it
					// invokes StartCircuit.
					List<byte> handshake = [];
					while (handshake.IndexOf(RecordSeparator) < 0)
					{
						WebSocketReceiveResult received = await socket.ReceiveAsync(buffer, aborted);
						handshake.AddRange(buffer.AsSpan(0, received.Count));
					}

					await socket.SendAsync(Encoding.UTF8.GetBytes("{}\u001e"), WebSocketMessageType.Binary, true,
						aborted);

					WebSocketReceiveResult invocation;
					do
					{
						invocation = await socket.ReceiveAsync(buffer, aborted);
					}
					while (!invocation.EndOfMessage);

					await socket.SendAsync(answer, WebSocketMessageType.Binary, true, aborted);

					WebSocketReceiveResult next;
					do
					{
						next = await socket.ReceiveAsync(buffer, aborted);
					}
					while (next.MessageType != WebSocketMessageType.Close);

					await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, aborted);
				});
			}))
			.Build();
		await host.StartAsync(cancellationToken);

		return host;
	}

	// [3, {}, invocationId, 1, error], length-prefixed. Short values only: the ID is a fixstr (under 32 bytes), the
	// error a str8 (under 256 bytes), and the whole body fits a one-byte length prefix (under 128 bytes).
	private static byte[] ErrorCompletion(string invocationId, string error)
	{
		byte[] id = Encoding.UTF8.GetBytes(invocationId);
		byte[] text = Encoding.UTF8.GetBytes(error);
		List<byte> body = [0x95, 0x03, 0x80, (byte)(0xa0 | id.Length), .. id, 0x01, 0xd9, (byte)text.Length, .. text];

		return [(byte)body.Count, .. body];
	}
}
