using SweetLog.Serilog.Protocol.Decoders;
using SweetLog.Serilog.Messaging.Senders;
using SweetLog.Serilog.Services;
using SweetLog.Serilog.Buffer;
using SweetLib.Memory.Unsafe;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Messaging.Loops;

public sealed class AcknowledgeProcessingLoop
{
    private readonly ConfigurationManager configurationManager;
    private readonly ReceivedAckDecoder ackDecoder;
    private readonly BatchResender batchResender;
    private readonly ClientSignals signals;
    private readonly MessageQueues queues;
    private readonly BufferManager buffer;

    public AcknowledgeProcessingLoop(ConfigurationManager configurationManager, ReceivedAckDecoder ackDecoder, ClientSignals signals, BufferManager buffer, BatchResender batchResender, MessageQueues queues)
    {
        this.configurationManager = configurationManager;
        this.batchResender = batchResender;
        this.ackDecoder = ackDecoder;
        this.signals = signals;
        this.buffer = buffer;
        this.queues = queues;
    }

    public async Task LoopAsync(ClientWebSocket client, CancellationToken token)
    {
        while (!token.IsCancellationRequested && client.State == WebSocketState.Open)
        {
            while (!token.IsCancellationRequested && client.State == WebSocketState.Open)
            {
                if (!queues.Acknowledgements.TryDequeue(out var bytes))
                    break;
                try
                {
                    var received = ackDecoder.Decode(bytes.AsSpan());

                    buffer.DeleteSavedBatches(in received, client, token);

                    long allocated = Interlocked.Read(ref MemoryStats.Allocated);
                    long freed = Interlocked.Read(ref MemoryStats.Freed);

                    Console.WriteLine($""" 
                        [MemoryStats]
                          allocated: {allocated} | freed: {freed} | currently allocated: {allocated - freed}
                        """);

                    configurationManager.SetConfiguration();

                    await batchResender.TrySend(client, token);
                }
                finally
                {
                    bytes.Dispose();
                }
            }

            await signals.Acknowledgement.WaitAsync(token);
        }
    }
}
