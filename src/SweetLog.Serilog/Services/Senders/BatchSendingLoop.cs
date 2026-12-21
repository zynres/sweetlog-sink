using SweetLog.Serilog.Buffer;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Services.Senders;

public sealed class BatchSendingLoop
{
    private readonly BufferManager buffer;

    public BatchSendingLoop(BufferManager buffer)
    {
        this.buffer = buffer;
    }

    public async Task SendingLoopAsync(ClientWebSocket client, TimeSpan interval, CancellationToken token)
    {
        using var timer = new PeriodicTimer(interval);

        Task<bool> timerTask = timer.WaitForNextTickAsync(token).AsTask();
        Task signalTask = buffer.BatchAvailable.WaitAsync(token);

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

                    signalTask = buffer.BatchAvailable.WaitAsync(token);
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
