using SweetLog.Serilog.Services.Decoders;
using SweetLog.Serilog.Common.Interfaces;
using SweetLog.Serilog.Common.Enums;
using SweetLib.Collections.Unsafe;
using SweetLog.Serilog.Buffer;
using SweetLib.Memory.Unsafe;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Services.Receivers;

public sealed class AcknowledgementReceiver : IReceiver
{
    public MessageType Type { get; set; } = MessageType.Acknowledge;

    private readonly ConfigurationManager configurationManager;
    private readonly ReceivedAckDecoder decoder;
    private readonly BufferManager buffer;
    private readonly SinkOptions options;

    public AcknowledgementReceiver(ConfigurationManager configurationManager, ReceivedAckDecoder decoder, BufferManager buffer, SinkOptions options)
    {
        this.configurationManager = configurationManager;
        this.decoder = decoder;
        this.options = options;
        this.buffer = buffer;
    }

    public Task Receive(ReadOnlySpan<byte> destination, ClientWebSocket client, CancellationToken token)
    {
        var received = decoder.Decode(destination);

        buffer.DeleteSavedBatches(in received, token);

        long allocated = Interlocked.Read(ref MemoryStats.Allocated);
        long freed = Interlocked.Read(ref MemoryStats.Freed);

        Console.WriteLine($""" 
            [MemoryStats]
             allocated: {allocated} | freed: {freed} | currently allocated: {allocated - freed}
            """);

        configurationManager.SetConfiguration();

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
