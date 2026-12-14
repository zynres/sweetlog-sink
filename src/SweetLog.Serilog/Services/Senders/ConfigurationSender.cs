using SweetLog.Serilog.Services.Encoders;
using SweetLib.Collections.Unsafe.Array;
using SweetLib.Collections.Unsafe;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Services.Senders;

public sealed class ConfigurationSender
{
    private readonly SendeableConfigurationEncoder encoder;
    private readonly ConfigurationManager manager;

    public ConfigurationSender(SendeableConfigurationEncoder encoder, ConfigurationManager manager)
    {
        this.manager = manager;
        this.encoder = encoder;
    }

    public async Task SendAsync(ClientWebSocket client, CancellationToken token)
    {
        try
        {
            var configuration = manager.GetOrCreateConfiguration();

            var buffer = new UnsafeArray<byte>(encoder.CalculateSize(in configuration, out int clientName, out int apiKey));

            encoder.Encode(buffer.AsSpan(), in configuration, clientName, apiKey);

            ReadOnlyMemory<byte> memory;

            unsafe
            {
                memory = new UnmanagedMemoryManager<byte>(
                    buffer.Data, (int)buffer.Length).Memory;
            }

            await client.SendAsync(memory, WebSocketMessageType.Binary, true, token);

            Console.WriteLine("Configuration Sended");

            buffer.Dispose();
        }
        catch (OperationCanceledException) { }
    }
}
