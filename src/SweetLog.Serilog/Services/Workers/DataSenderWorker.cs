using SweetLog.Serilog.Common.Interfaces;
using SweetLog.Serilog.Services.Senders;
using SweetLib.Collections.Unsafe.List;
using SweetLog.Serilog.Common.Enums;
using Microsoft.Extensions.Hosting;
using SweetLib.Collections.Unsafe;
using SweetLog.Serilog.Buffer;
using System.Net.WebSockets;
using Serilog;

namespace SweetLog.Serilog.Services.Workers;

public class DataSenderWorker : BackgroundService
{
    private readonly ConfigurationManager configuration;
    private readonly SinkOptions options;

    private readonly HeartbeatSendingLoop heartbeatLoop;
    private readonly BatchSendingLoop batchLoop;
    private readonly BatchSender batchSender;

    private readonly BufferManager buffer;

    private readonly Dictionary<MessageType, IReceiver> receivers;

    private UnsafeList<byte> receivingBuffer;
    private readonly Memory<byte> receivingMemory;

    public DataSenderWorker(ConfigurationManager configuration, SinkOptions options, HeartbeatSendingLoop heartbeatLoop, BufferManager buffer, BatchSendingLoop batchLoop, BatchSender batchSender, IEnumerable<IReceiver> receivers)
    {
        this.configuration = configuration;
        this.options = options;

        this.heartbeatLoop = heartbeatLoop;
        this.batchSender = batchSender;
        this.batchLoop = batchLoop;

        this.buffer = buffer;

        this.receivers = receivers.ToDictionary(selector => selector.Type);

        receivingBuffer = new UnsafeList<byte>(22);

        unsafe
        {
            receivingMemory = new UnmanagedMemoryManager<byte>(
                    receivingBuffer.Data, (int)receivingBuffer.Capacity).Memory;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            using var client = new ClientWebSocket();

            batchSender.clientSocket = client;

            using var connectionCts =
                CancellationTokenSource.CreateLinkedTokenSource(token);

            try
            {
                await client.ConnectAsync(
                    new Uri(options.Uri.AbsoluteUri + "ws"),
                    token);

                Console.WriteLine("Client connected");

                var sendingTask = SendingLoop(client, connectionCts.Token);
                var receivingTask = ReceiveLoop(client, connectionCts.Token);

                await Task.WhenAny(sendingTask, receivingTask);

                connectionCts.Cancel();

                await Task.WhenAll(sendingTask, receivingTask);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                Console.WriteLine("Log sender cancelled");
                break;
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("WebSocket connection cancelled");
            }
            catch (WebSocketException ex)
            {
                Console.WriteLine($"WebSocket error: {ex.Message}");
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
            }
            finally
            {
                connectionCts.Cancel();

                try
                {
                    if (client.State is WebSocketState.Open or WebSocketState.CloseReceived)
                    {
                        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));

                        await client.CloseAsync(
                            WebSocketCloseStatus.NormalClosure,
                            "Application closing",
                            timeout.Token);
                    }
                }
                catch (OperationCanceledException)
                {
                    Console.WriteLine("WebSocket closing timed out or was cancelled");
                }
                catch (WebSocketException ex)
                {
                    Console.WriteLine($"WebSocket error: {ex.Message}");
                }
            }

            if (!token.IsCancellationRequested)
            {
                Console.WriteLine("Reconnecting in 5 seconds...");

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    public async override Task StopAsync(CancellationToken token)
    {
        await base.StopAsync(token);

        Log.CloseAndFlush();

        try
        {
            configuration.SetConfiguration();
            buffer.SaveRemainedBatches();
        }
        finally
        {
            buffer.Dispose();
        }
    }

    public override void Dispose()
    {
        receivingBuffer.Dispose();
    }

    private async Task SendingLoop(ClientWebSocket client, CancellationToken token)
    {
        Task batchSendingLoop = batchLoop.SendingLoopAsync(client, options.FlushInterval, token);
        Task heartbeatSendingLoop = heartbeatLoop.SendingLoopAsync(client, options.HeartbeatInterval, token);

        await Task.WhenAll(batchSendingLoop, heartbeatSendingLoop);
    }

    private async Task ReceiveLoop(ClientWebSocket client, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && client.State == WebSocketState.Open)
            {
                var result = await client.ReceiveAsync(
                    receivingMemory[(int)receivingBuffer.Length..], token);

                receivingBuffer.Length += (uint)result.Count;

                if (result.EndOfMessage)
                {
                    try
                    {
                        if (receivingBuffer.Length == 0)
                            continue;

                        await receivers[(MessageType)receivingBuffer[0]]
                            .Receive(receivingBuffer.AsSpan(), client, token);
                    }
                    finally
                    {
                        receivingBuffer.Length = 0;
                    }
                }
            }
        }
        catch (OperationCanceledException) { }
    }
}
