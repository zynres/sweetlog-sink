using SweetLog.Serilog.Common.Interfaces;
using SweetLog.Serilog.Services.Senders;
using SweetLog.Serilog.Common.Enums;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Services.Receivers;

public sealed class ConfigurationSendingReceiver : IReceiver
{
    public MessageType Type { get; set; } = MessageType.AskConf;

    private readonly ConfigurationSender sender;

    public ConfigurationSendingReceiver(ConfigurationSender sender)
    {
        this.sender = sender;
    }

    public Task Receive(ReadOnlySpan<byte> destination, ClientWebSocket client, CancellationToken token)
    {
        return sender.SendAsync(client, token);
    }
}
