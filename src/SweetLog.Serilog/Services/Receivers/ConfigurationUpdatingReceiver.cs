using SweetLog.Serilog.Services.Decoders;
using SweetLog.Serilog.Common.Interfaces;
using SweetLog.Serilog.Common.Enums;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Services.Receivers;

public sealed class ConfigurationUpdatingReceiver : IReceiver
{
    public MessageType Type { get; set; } = MessageType.UpdateConf;

    private readonly UpdatedConfigurationDecoder decoder;
    private readonly ConfigurationManager manager;

    public ConfigurationUpdatingReceiver(ConfigurationManager manager, UpdatedConfigurationDecoder decoder)
    {
        this.manager = manager;
        this.decoder = decoder;
    }

    public Task Receive(ReadOnlySpan<byte> destination, ClientWebSocket client, CancellationToken token)
    {
        decoder.Decode(destination, manager.Data);

        manager.SetConfiguration();

        Console.WriteLine("Received Updated Configuration");

        return Task.CompletedTask;
    }
}
