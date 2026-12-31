using SweetLog.Serilog.Services;
using SweetLog.Serilog.Buffer;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Messaging.Loops;

public sealed class BatchSendingLoop
{
    private readonly ClientSignals signals;
    private readonly BufferManager buffer;
    private readonly SinkOptions options;

    public BatchSendingLoop(ClientSignals signals, BufferManager buffer, SinkOptions options)
    {
        this.options = options;
        this.signals = signals;
        this.buffer = buffer;
    }

    public async Task LoopAsync(ClientWebSocket client, CancellationToken token)
    {
        using var timer = new PeriodicTimer(options.FlushInterval);

        Task<bool> timerTask = timer.WaitForNextTickAsync(token).AsTask();
        Task signalTask = signals.BatchAvailable.WaitAsync(token);

        try
        {
            while (!token.IsCancellationRequested && client.State == WebSocketState.Open)
            {
                Task completed = await Task.WhenAny(timerTask, signalTask);

                if (completed == timerTask)
                {
                    if (!await timerTask)
                        break;

                    buffer.FlushBatchForcibly();

                    timerTask = timer.WaitForNextTickAsync(token).AsTask();
                }
                else
                {
                    await signalTask;

                    signalTask = signals.BatchAvailable.WaitAsync(token);
                }

                while (!token.IsCancellationRequested && client.State == WebSocketState.Open)
                {
                    ReadOnlyMemory<byte> batchMemory = buffer.DequeueBatch();

                    if (batchMemory.Length == 0)
                        break;

                    await client.SendAsync(
                        batchMemory, WebSocketMessageType.Binary, true, token);
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }
}
