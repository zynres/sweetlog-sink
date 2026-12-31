using SweetLog.Serilog.Common.Interfaces;
using SweetLog.Serilog.Common.Enums;
using SweetLib.Collections.Unsafe;

namespace SweetLog.Serilog.Services.Dispatchers;

public sealed class ConfigurationRequestDispatcher : IMessageDispatcher
{
    public MessageType Type { get; } = MessageType.ConfigurationRequest;

    private readonly ClientSignals signals;

    public ConfigurationRequestDispatcher(ClientSignals signals)
    {
        this.signals = signals;
    }

    public void Dispatch(in UnsafeList<byte> bytes)
    {
        ClientSignals.SafeRelease(signals.ConfigurationRequest);
    }
}
