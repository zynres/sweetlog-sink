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

        try
        {
            await timer.WaitForNextTickAsync(token);

            while (!token.IsCancellationRequested && client.State == WebSocketState.Open)
            {
                ReadOnlyMemory<byte> batchMemory = buffer.DequeueBatch();

                if (batchMemory.Length != 0)
                {
                    await client.SendAsync(batchMemory, WebSocketMessageType.Binary, true, token);

                    // Console.WriteLine($"Bytes Sended: {batchMemory.Length}:bytes");
                }

                if (buffer.Ram.PendingBatches.Length == 0)
                {
                    if (!await timer.WaitForNextTickAsync(token))
                        break;
                }
            }
        }
        catch (OperationCanceledException) { }
    }
}
