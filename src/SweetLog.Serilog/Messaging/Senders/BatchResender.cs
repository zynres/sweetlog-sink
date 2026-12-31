using SweetLib.Collections.Unsafe.Concurrent;
using SweetLog.Serilog.Common.Data;
using SweetLib.Memory.Unsafe;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Messaging.Senders;

public sealed class BatchResender
{
    private readonly UnsafeConcurrentQueue<Batch> pendingResends;

    public uint PendingResendCount => pendingResends.Length;

    public BatchResender()
    {
        pendingResends = new(64 / 2);
    }

    public void EnqueueResending(ref SavedBatch saved)
    {
        saved.Timestamp = DateTime.UtcNow;

        Span<byte> destination = saved.Batch.Bytes.AsSpan();

        destination[1] = ++saved.ResendingCount;

        pendingResends.Enqueue(saved.Batch);
    }

    public async Task TrySend(ClientWebSocket client, CancellationToken token)
    {
        if (pendingResends.Length == 0)
            return;

        Console.WriteLine($"Resending Batches: {pendingResends.Length}:count");

        while (!token.IsCancellationRequested && client.State == WebSocketState.Open)
        {
            if (!pendingResends.TryDequeue(out var batch))
                break;

            Memory<byte> memory;

            unsafe
            {
                memory = new UnmanagedMemoryManager<byte>(batch.Bytes.Data, (int)batch.Bytes.Length).Memory;
            }

            await client.SendAsync(memory, WebSocketMessageType.Binary, true, token);
        }
    }

    public void Dispose()
    {
        pendingResends.Dispose();
    }
}
