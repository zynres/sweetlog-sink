using SweetLog.Serilog.Protocol.Encoders;
using SweetLib.Collections.Unsafe;
using SweetLog.Serilog.Services;
using SweetLib.Memory.Unsafe;
using System.Net.WebSockets;
using SweetLog.Serilog.Common.Data;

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
            var snapshot = clientConfig.Read(data => new ConfigurationSnapshot()
            {
                ClientName = data.ClientName,
                License = data.License,
                ApiKey = data.ApiKey,

                NextBatchId = data.NextBatchId,
                ReadQuantum = data.ReadQuantum,
                BatchSize = data.BatchSize
            });

            var buffer = new UnsafeArray<byte>(encoder.CalculateSize(in snapshot, out int clientName, out int apiKey));

            encoder.Encode(buffer.AsSpan(), in snapshot, clientName, apiKey);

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
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }
}
