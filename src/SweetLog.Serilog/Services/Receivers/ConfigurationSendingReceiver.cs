using SweetLog.Serilog.Common.Interfaces;
using SweetLog.Serilog.Common.Enums;
using SweetLib.Collections.Unsafe;

namespace SweetLog.Serilog.Services.Receivers;

public sealed class ConfigurationSendingReceiver : IReceiver
{
    public MessageType Type { get; } = MessageType.ConfigurationRequest;

    private readonly ClientSignals signals;

    public ConfigurationSendingReceiver(ClientSignals signals)
    {
        this.signals = signals;
    }

    public void Receive(UnsafeArray<byte> bytes)
    {
        ClientSignals.SafeRelease(signals.ConfigurationRequest);
    }
}
