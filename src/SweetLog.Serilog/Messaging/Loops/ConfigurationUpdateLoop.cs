using SweetLog.Serilog.Protocol.Decoders;
using SweetLog.Serilog.Services;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Messaging.Loops;

public sealed class ConfigurationUpdateLoop
{
    private readonly UpdatedConfigurationDecoder decoder;
    private readonly ClientConfiguration clientConfig;
    private readonly ClientSignals signals;
    private readonly MessageQueues queues;

    public ConfigurationUpdateLoop(ClientSignals signals, MessageQueues queues, ClientConfiguration clientConfig, UpdatedConfigurationDecoder decoder)
    {
        this.clientConfig = clientConfig;
        this.signals = signals;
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
                        decoder.Decode(bytes.AsSpan(), out var snapshot);

                        clientConfig.Update(data =>
                        {
                            data.NextBatchId = Math.Max(data.NextBatchId, snapshot.NextBatchId);
                            data.ClientName = snapshot.ClientName;

                        });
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
