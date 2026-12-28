using SweetLog.Serilog.Services.Decoders;
using SweetLog.Serilog.Common.Interfaces;
using SweetLog.Serilog.Common.Enums;
using SweetLog.Serilog.Buffer;
using SweetLib.Memory.Unsafe;
using System.Net.WebSockets;
using SweetLog.Serilog.Services.Senders;

namespace SweetLog.Serilog.Services.Receivers;

public sealed class AcknowledgementReceiver : IReceiver
{
    public MessageType Type { get; set; } = MessageType.Acknowledge;

    private readonly ConfigurationManager configurationManager;
    private readonly ReceivedAckDecoder ackDecoder;
    private readonly BufferManager buffer;

    private readonly BatchReSender batchReSender;

    public AcknowledgementReceiver(ConfigurationManager configurationManager, ReceivedAckDecoder ackDecoder, BatchReSender batchReSender, BufferManager buffer)
    {
        this.configurationManager = configurationManager;
        this.batchReSender = batchReSender;
        this.ackDecoder = ackDecoder;
        this.buffer = buffer;
    }

    public Task Receive(ReadOnlySpan<byte> destination, ClientWebSocket client, CancellationToken token)
    {
        var received = ackDecoder.Decode(destination);

        buffer.DeleteSavedBatches(in received, client, token);

        long allocated = Interlocked.Read(ref MemoryStats.Allocated);
        long freed = Interlocked.Read(ref MemoryStats.Freed);

        Console.WriteLine($""" 
            [MemoryStats]
             allocated: {allocated} | freed: {freed} | currently allocated: {allocated - freed}
            """);

        configurationManager.SetConfiguration();

        if (buffer.Ram.PendingResendCount == 0)
            return Task.CompletedTask;

        _ = batchReSender.ReSend(client, token);

        return Task.CompletedTask;
    }
}
