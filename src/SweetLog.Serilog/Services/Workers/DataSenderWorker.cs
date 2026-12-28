using SweetLog.Serilog.Services.Receivers;
using SweetLog.Serilog.Services.Senders;
using Microsoft.Extensions.Hosting;
using SweetLog.Serilog.Buffer;
using SweetLib.Memory.Unsafe;
using System.Net.WebSockets;
using Serilog;

namespace SweetLog.Serilog.Services.Workers;

public class DataSenderWorker : BackgroundService
{
    private readonly ConfigurationManager configuration;
    private readonly BufferManager buffer;
    private readonly SinkOptions options;

    private readonly BatchReSender batchReSender;
    private readonly BatchSendingLoop batchLoop;
    private readonly ReceivingLoop receiveLoop;

    public DataSenderWorker(ConfigurationManager configuration, SinkOptions options, BufferManager buffer, ReceivingLoop receiveLoop, BatchSendingLoop batchLoop, BatchReSender batchReSender)
    {
        this.configuration = configuration;
        this.options = options;
        this.buffer = buffer;

        this.batchReSender = batchReSender;
        this.receiveLoop = receiveLoop;
        this.batchLoop = batchLoop;
    }

    protected override async Task ExecuteAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            using var client = new ClientWebSocket();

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
        batchReSender.Dispose();

        long allocated = Interlocked.Read(ref MemoryStats.Allocated);
        long freed = Interlocked.Read(ref MemoryStats.Freed);

        Console.WriteLine($""" 
            [MemoryStats]
             allocated: {allocated} | freed: {freed} | currently allocated: {allocated - freed}
            """);
    }

    private Task SendingLoop(ClientWebSocket client, CancellationToken token) =>
        batchLoop.SendingLoopAsync(client, options.FlushInterval, token);

    private Task ReceiveLoop(ClientWebSocket client, CancellationToken token) =>
        receiveLoop.ReceivingLoopAsync(client, token);
}
