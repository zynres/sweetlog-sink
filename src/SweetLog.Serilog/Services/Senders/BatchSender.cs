using SweetLib.Collections.Unsafe.Array;
using SweetLib.Collections.Unsafe.List;
using SweetLib.Collections.Unsafe;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Services.Senders;

public sealed class BatchSender
{
    public ClientWebSocket clientSocket = null!;
    public UnsafeList<byte> SheduledBatches;

    public BatchSender()
    {
        SheduledBatches = new(22); // for sending batch headers
    }

    public void SetSocket(ClientWebSocket clientSocket)
    {
        this.clientSocket = clientSocket;
    }

    public async Task SendAsync(UnsafeArray<byte> bytes, CancellationToken token)
    {
        SheduledBatches.AddRange(bytes);

        bytes.Dispose();

        if (clientSocket == null || clientSocket.State != WebSocketState.Open)
            return;

        Memory<byte> memory;

        unsafe
        {
            memory = new UnmanagedMemoryManager<byte>(SheduledBatches.Data, (int)SheduledBatches.Length).Memory;
        }

        await clientSocket.SendAsync(
            memory, WebSocketMessageType.Binary, true, token);

        Console.WriteLine($"Sended sheduled bytes: {SheduledBatches.Length}");

        SheduledBatches.Length = 0;
    }

    public void Dispose()
    {
        SheduledBatches.Dispose();
    }
}
