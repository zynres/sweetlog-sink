using SweetLog.Serilog.Services.Decoders;
using SweetLog.Serilog.Common.Interfaces;
using SweetLib.Collections.Unsafe.List;
using SweetLog.Serilog.Common.Enums;
using SweetLib.Collections.Unsafe;
using SweetLog.Serilog.Buffer;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Services.Receivers;

public sealed class HeartbeatReceiver : IReceiver
{
    public MessageType Type { get; set; } = MessageType.Heartbeat;

    private readonly ReceivedHeartbeatDecoder decoder;
    private readonly BufferManager buffer;
    private readonly SinkOptions options;

    public HeartbeatReceiver(ReceivedHeartbeatDecoder decoder, BufferManager buffer, SinkOptions options)
    {
        this.decoder = decoder;
        this.options = options;
        this.buffer = buffer;
    }

    public Task Receive(ReadOnlySpan<byte> destination, ClientWebSocket client, CancellationToken token)
    {
        var received = decoder.Decode(destination);

        Console.WriteLine($"""
            ReceivedHeartbeat: 
              LastSequenceId: {received.LastSequenceId}, 
              Bitmap: {received.Bitmap}, 
              BitmapBitCount: {received.BitmapBitCount}
            """);

        buffer.DeleteSavedBatches(in received, token);

        if (buffer.Ram.PendingResendCount == 0)
            return Task.CompletedTask;

        _ = ReSendBatches(client, token);

        return Task.CompletedTask;
    }

    private async Task ReSendBatches(ClientWebSocket client, CancellationToken token)
    {
        var bytes = new UnsafeList<byte>(options.BatchSize);

        for (uint i = 0; i < buffer.Ram.PendingResendCount; i++)
            bytes.AddRange(buffer.Ram.SavedBatches.Get(i).Batch.Bytes);

        buffer.Ram.PendingResendCount = 0;

        Memory<byte> memory;

        unsafe
        {
            memory = new UnmanagedMemoryManager<byte>(bytes.Data, (int)bytes.Length).Memory;
        }

        await client.SendAsync(memory, WebSocketMessageType.Binary, true, token);

        Console.WriteLine($"ReSended Bytes Count: {bytes.Length}");

        bytes.Dispose();
    }
}
