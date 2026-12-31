using SweetLib.Collections.Unsafe;
using SweetLib.Memory.Unsafe;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Messaging.Senders;

public sealed class EmptyBatchSender
{
    private UnsafeList<byte> SheduledBatches;

    public EmptyBatchSender()
    {
        SheduledBatches = new(22); // for sending batch headers
    }

    public async Task SendAsync(UnsafeArray<byte> bytes, ClientWebSocket socket, CancellationToken token)
    {
        SheduledBatches.AddRange(bytes);

        bytes.Dispose();

        if (socket == null || socket.State != WebSocketState.Open)
            return;

        Memory<byte> memory;

        unsafe
        {
            memory = new UnmanagedMemoryManager<byte>(SheduledBatches.Data, (int)SheduledBatches.Length).Memory;
        }

        await socket.SendAsync(
            memory, WebSocketMessageType.Binary, true, token);

        Console.WriteLine($"Sended sheduled bytes: {SheduledBatches.Length}");

        SheduledBatches.Length = 0;
    }

    public void Dispose()
    {
        SheduledBatches.Dispose();
    }
}
