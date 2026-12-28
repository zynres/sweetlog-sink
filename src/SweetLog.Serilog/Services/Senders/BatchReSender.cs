using SweetLib.Collections.Unsafe.Concurrent;
using SweetLog.Serilog.Common.Data;
using SweetLog.Serilog.Buffer;
using SweetLib.Memory.Unsafe;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Services.Senders;

public sealed class BatchReSender
{
    private UnsafeConcurrentQueue<Batch> resendingBatches;
    private readonly BufferManager buffer;
    private readonly SinkOptions options;

    public BatchReSender(SinkOptions options, BufferManager buffer)
    {
        this.options = options;
        this.buffer = buffer;
    }

    public async Task ReSend(ClientWebSocket client, CancellationToken token)
    {
        for (uint i = 0; i < buffer.Ram.PendingResendCount; i++)
            resendingBatches.Enqueue(in buffer.Ram.SavedBatches.Get(i).Batch);

        buffer.Ram.PendingResendCount = 0;

        Console.WriteLine($"ReSending Batches: {resendingBatches.Length}:count");

        while (!token.IsCancellationRequested && client.State == WebSocketState.Open)
        {
            if (!resendingBatches.TryDequeue(out var batch))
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
        resendingBatches.Dispose();
    }
}
