using System.Net.WebSockets;
using SweetLib.Collections.Unsafe;
using SweetLib.Memory.Unsafe;
using SweetLog.Serilog.Common.Enums;
using SweetLog.Serilog.Common.Interfaces;

namespace SweetLog.Serilog.Services.Receivers;

public sealed class ReceivingLoop
{
    private UnsafeList<byte> receivingBuffer;
    private readonly Memory<byte> receivingMemory;

    private readonly Dictionary<MessageType, IReceiver> receivers;

    public ReceivingLoop(IEnumerable<IReceiver> receivers)
    {
        this.receivers = receivers.ToDictionary(selector => selector.Type);
        receivingBuffer = new UnsafeList<byte>(22);

        unsafe
        {
            receivingMemory = new UnmanagedMemoryManager<byte>(
                    receivingBuffer.Data, (int)receivingBuffer.Capacity).Memory;
        }
    }

    public async Task ReceivingLoopAsync(ClientWebSocket client, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && client.State == WebSocketState.Open)
            {
                var result = await client.ReceiveAsync(
                    receivingMemory[(int)receivingBuffer.Length..], token);

                receivingBuffer.Length += (uint)result.Count;

                if (result.EndOfMessage)
                {
                    try
                    {
                        if (receivingBuffer.Length == 0)
                            continue;

                        await receivers[(MessageType)receivingBuffer[0]]
                            .Receive(receivingBuffer.AsSpan(), client, token);
                    }
                    finally
                    {
                        receivingBuffer.Length = 0;
                    }
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    public void Dispose()
    {
        receivingBuffer.Dispose();
    }
}
