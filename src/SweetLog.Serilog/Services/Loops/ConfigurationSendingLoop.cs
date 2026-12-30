using SweetLog.Serilog.Services.Senders;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Services.Loops;

public sealed class ConfigurationSendingLoop
{
    private readonly ConfigurationSender sender;
    private readonly ClientSignals signals;

    public ConfigurationSendingLoop(ClientSignals signals, ConfigurationSender sender)
    {
        this.signals = signals;
        this.sender = sender;
    }
    public async Task LoopAsync(ClientWebSocket client, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && client.State == WebSocketState.Open)
            {
                await sender.SendAsync(client, token);

                await signals.ConfigurationRequest.WaitAsync(token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }
}
