using SweetLog.Serilog.Messaging.Loops;
using Microsoft.Extensions.Hosting;
using SweetLog.Serilog.Messaging;
using SweetLog.Serilog.Buffer;
using SweetLib.Memory.Unsafe;
using System.Net.WebSockets;
using Serilog;

namespace SweetLog.Serilog.Services;

public class LoopSupervisor : BackgroundService
{
    private readonly ConfigurationManager configurationManager;
    private readonly MessageQueues queues;
    private readonly BufferManager buffer;
    private readonly SinkOptions options;

    private readonly AcknowledgeProcessingLoop acknowledgeProcessingLoop;
    private readonly ConfigurationResponseLoop configurationResponseLoop;
    private readonly ConfigurationUpdateLoop configurationUpdateLoop;
    private readonly MessageReceivingLoop messageReceivingLoop;
    private readonly BatchSendingLoop batchSendingLoop;

    public LoopSupervisor(
        ConfigurationManager configurationManager, MessageQueues queues, SinkOptions options, BufferManager buffer, MessageReceivingLoop messageReceivingLoop, BatchSendingLoop batchSendingLoop,
        ConfigurationUpdateLoop configurationUpdateLoop, ConfigurationResponseLoop configurationResponseLoop, AcknowledgeProcessingLoop acknowledgeProcessingLoop)
    {
        this.configurationManager = configurationManager;
        this.options = options;
        this.queues = queues;
        this.buffer = buffer;

        this.acknowledgeProcessingLoop = acknowledgeProcessingLoop;
        this.configurationResponseLoop = configurationResponseLoop;
        this.configurationUpdateLoop = configurationUpdateLoop;
        this.messageReceivingLoop = messageReceivingLoop;
        this.batchSendingLoop = batchSendingLoop;
    }

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await base.StartAsync(cancellationToken);

        configurationManager.Initialization();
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
                    new Uri(options.Uri.AbsoluteUri + "ws"), token);

                Console.WriteLine("Client connected");

                var acknowledgeProcessingTask = acknowledgeProcessingLoop.LoopAsync(client, connectionCts.Token);
                var configurationResponseTask = configurationResponseLoop.LoopAsync(client, connectionCts.Token);
                var configurationUpdateTask = configurationUpdateLoop.LoopAsync(client, connectionCts.Token);
                var messageReceivingTask = messageReceivingLoop.LoopAsync(client, connectionCts.Token);
                var batchSendingTask = batchSendingLoop.LoopAsync(client, connectionCts.Token);

                await Task.WhenAny(batchSendingTask, messageReceivingTask, configurationUpdateTask, configurationResponseTask, acknowledgeProcessingTask);

                connectionCts.Cancel();

                await Task.WhenAll(batchSendingTask, messageReceivingTask, configurationUpdateTask, configurationResponseTask, acknowledgeProcessingTask);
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

    public override async Task StopAsync(CancellationToken token)
    {
        await base.StopAsync(token);

        Log.CloseAndFlush();

        try
        {
            configurationManager.SetConfiguration();
            buffer.SaveRemainedBatches();
        }
        finally
        {
            buffer.Dispose();

            messageReceivingLoop.Dispose();
            queues.Dispose();

            long allocated = Interlocked.Read(ref MemoryStats.Allocated);
            long freed = Interlocked.Read(ref MemoryStats.Freed);

            Console.WriteLine($""" 
                [MemoryStats]
                  allocated: {allocated} | freed: {freed} | currently allocated: {allocated - freed}
                """);
        }
    }
}
