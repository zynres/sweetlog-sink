using SweetLog.Serilog.Common.Interfaces;
using SweetLog.Serilog.Common.Enums;
using SweetLib.Collections.Unsafe;
using SweetLib.Memory.Unsafe;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Messaging.Loops;

public sealed class MessageReceivingLoop
{
    private readonly Memory<byte> receivingMemory;
    private UnsafeList<byte> receivingBuffer;

    private readonly Dictionary<MessageType, IMessageDispatcher> dispatchers;

    public MessageReceivingLoop(IEnumerable<IMessageDispatcher> dispatchers)
    {
        this.dispatchers = dispatchers.ToDictionary(selector => selector.Type);

        receivingBuffer = new UnsafeList<byte>(22);

        unsafe
        {
            receivingMemory = new UnmanagedMemoryManager<byte>(
                receivingBuffer.Data, (int)receivingBuffer.Capacity).Memory;
        }
    }

    public async Task LoopAsync(ClientWebSocket client, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && client.State == WebSocketState.Open)
            {
                var result = await client.ReceiveAsync(
                    receivingMemory[(int)receivingBuffer.Length..], token);

                if (result.MessageType == WebSocketMessageType.Close)
                    break;

                receivingBuffer.Length += (uint)result.Count;

                if (result.EndOfMessage)
                {
                    try
                    {
                        if (receivingBuffer.Length == 0)
                            continue;

                        dispatchers[(MessageType)receivingBuffer[0]]
                            .Dispatch(in receivingBuffer);
                    }
                    finally
                    {
                        receivingBuffer.Length = 0;
                    }
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    public void Dispose()
    {
        receivingBuffer.Dispose();
    }
}
