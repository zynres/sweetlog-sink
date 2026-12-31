using SweetLog.Serilog.Protocol.Decoders;
using SweetLog.Serilog.Services;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Messaging.Loops;

public sealed class ConfigurationUpdateLoop
{
    private readonly UpdatedConfigurationDecoder decoder;
    private readonly ConfigurationManager manager;
    private readonly ClientSignals signals;
    private readonly MessageQueues queues;

    public ConfigurationUpdateLoop(ClientSignals signals, MessageQueues queues, ConfigurationManager manager, UpdatedConfigurationDecoder decoder)
    {
        this.signals = signals;
        this.manager = manager;
        this.decoder = decoder;
        this.queues = queues;
    }
    public async Task LoopAsync(ClientWebSocket client, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && client.State == WebSocketState.Open)
            {
                while (!token.IsCancellationRequested && client.State == WebSocketState.Open)
                {
                    if (!queues.ConfigurationUpdates.TryDequeue(out var bytes))
                        break;
                    try
                    {
                        decoder.Decode(bytes.AsSpan(), manager.Data);

                        manager.SetConfiguration();
                    }
                    finally
                    {
                        bytes.Dispose();
                    }
                }

                await signals.ConfigurationUpdate.WaitAsync(token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }
}
