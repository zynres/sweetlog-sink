using SweetLog.Serilog.Services.Encoders;
using SweetLib.Collections.Unsafe.Array;
using SweetLib.Collections.Unsafe;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Services.Senders;

public sealed class HeartbeatSendingLoop : IDisposable
{
    private readonly ConfigurationManager configuration;
    private readonly HeartbeatEncoder encoder;
    private UnsafeArray<byte> buffer;

    public HeartbeatSendingLoop(ConfigurationManager configuration, HeartbeatEncoder encoder)
    {
        this.configuration = configuration;
        this.encoder = encoder;

        buffer = new UnsafeArray<byte>(1 + 8); // 1 messageType, 8 timestamp
    }

    public async Task SendingLoopAsync(ClientWebSocket client, TimeSpan interval, CancellationToken token)
    {
        using var timer = new PeriodicTimer(interval);

        try
        {
            while (await timer.WaitForNextTickAsync(token) && !token.IsCancellationRequested && client.State == WebSocketState.Open)
            {
                configuration.SetConfiguration();

                ReadOnlyMemory<byte> heartbeatMemory = BeatHeart();

                await client.SendAsync(heartbeatMemory, WebSocketMessageType.Binary, true, token);

                Console.WriteLine("Heartbeat Sended");

                long allocated = Interlocked.Read(ref MemoryStats.Allocated);
                long freed = Interlocked.Read(ref MemoryStats.Freed);

                Console.WriteLine($""" 
                    [MemoryStats]
                     allocated: {allocated} | freed: {freed} | currently allocated: {allocated - freed}
                    """);
            }
        }
        catch (OperationCanceledException) { }
    }

    private Memory<byte> BeatHeart()
    {
        var prepared = encoder.GetPreparedHeartbeat();

        int position = 0;

        encoder.Encode(in prepared, buffer.AsSpan(), ref position);

        unsafe
        {
            return new UnmanagedMemoryManager<byte>(
                buffer.Data, (int)buffer.Length).Memory;
        }
    }

    public void Dispose()
    {
        buffer.Dispose();

        long allocated = Interlocked.Read(ref MemoryStats.Allocated);
        long freed = Interlocked.Read(ref MemoryStats.Freed);

        Console.WriteLine($""" 
            [MemoryStats]
             allocated: {allocated} | freed: {freed} | currently allocated: {allocated - freed}
            """);
    }
}
