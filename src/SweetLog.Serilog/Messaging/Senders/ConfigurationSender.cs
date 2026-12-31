using SweetLog.Serilog.Protocol.Encoders;
using SweetLib.Collections.Unsafe;
using SweetLog.Serilog.Services;
using SweetLib.Memory.Unsafe;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Messaging.Senders;

public sealed class ConfigurationSender
{
    private readonly SendeableConfigurationEncoder encoder;
    private readonly ClientConfiguration clientConfig;

    public ConfigurationSender(SendeableConfigurationEncoder encoder, ClientConfiguration clientConfig)
    {
        this.clientConfig = clientConfig;
        this.encoder = encoder;
    }

    public async Task SendAsync(ClientWebSocket client, CancellationToken token)
    {
        try
        {
            var config = clientConfig.GetOrCreateConfiguration();

            var buffer = new UnsafeArray<byte>(encoder.CalculateSize(in config, out int clientName, out int apiKey));

            encoder.Encode(buffer.AsSpan(), in config, clientName, apiKey);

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
