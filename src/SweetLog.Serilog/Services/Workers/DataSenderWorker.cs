using SweetLog.Serilog.Common.Interfaces;
using SweetLog.Serilog.Services.Senders;
using SweetLib.Collections.Unsafe.List;
using SweetLog.Serilog.Common.Enums;
using Microsoft.Extensions.Hosting;
using SweetLib.Collections.Unsafe;
using System.Net.WebSockets;
using SweetLog.Serilog.Buffer;

namespace SweetLog.Serilog.Services.Workers;

public class DataSenderWorker : BackgroundService
{
    private readonly SinkOptions options;

    private readonly HeartbeatSendingLoop heartbeatLoop;
    private readonly BatchSendingLoop batchLoop;
    private readonly BatchSender batchSender;

    private readonly BufferManager buffer;

    private readonly Dictionary<MessageType, IReceiver> receivers;

    private UnsafeList<byte> receivingBuffer;
    private readonly Memory<byte> receivingMemory;

    public DataSenderWorker(SinkOptions options, HeartbeatSendingLoop heartbeatLoop, BufferManager buffer, BatchSendingLoop batchLoop, BatchSender batchSender, IEnumerable<IReceiver> receivers)
    {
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
        bool connected = false;

        while (!token.IsCancellationRequested)
        {
            using var client = new ClientWebSocket();

            batchSender.clientSocket = client;

            try
            {
                await client.ConnectAsync(
                    new Uri(options.Uri.AbsoluteUri + "ws"),
                    token);

                connected = true;

                Console.WriteLine("Client connected");

                _ = SendingLoop(client, token);
                await ReceiveLoop(client, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                Console.WriteLine("Log sender cancelled");

                break;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);

                await Task.Delay(1000, token);
            }
            finally
            {
                if (connected && client.State == WebSocketState.Open || client.State == WebSocketState.CloseReceived)
                {
                    await client.CloseAsync(
                        WebSocketCloseStatus.NormalClosure,
                        "Application closing",
                        CancellationToken.None);

                    connected = false;
                }
            }
        }
    }

    public async override Task StopAsync(CancellationToken token)
    {
        await base.StopAsync(token);

        try
        {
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
        while (!token.IsCancellationRequested && client.State == WebSocketState.Open && client.State != WebSocketState.CloseReceived)
        {
            var result = await client.ReceiveAsync(
                receivingMemory[(int)receivingBuffer.Length..], token);

            receivingBuffer.Length += (uint)result.Count;

            if (result.EndOfMessage)
            {
                await receivers[(MessageType)receivingBuffer[0]]
                    .Receive(receivingBuffer.AsSpan(), client, token);

                receivingBuffer.Length = 0;
            }
        }
    }
}
