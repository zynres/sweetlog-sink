using SweetLog.Serilog.Common.Interfaces;
using SweetLog.Serilog.Common.Enums;
using SweetLib.Collections.Unsafe;

namespace SweetLog.Serilog.Services.Receivers;

public sealed class ConfigurationUpdatingReceiver : IReceiver
{
    public MessageType Type { get; } = MessageType.ConfigurationUpdate;

    private readonly ClientSignals signals;
    private readonly MessageQueues queues;

    public ConfigurationUpdatingReceiver(ClientSignals signals, MessageQueues queues)
    {
        this.signals = signals;
        this.queues = queues;
    }

    public void Receive(UnsafeArray<byte> buffer)
    {
        try
        {
            queues.ConfigurationUpdates.Enqueue(buffer);
        }
        finally
        {
            ClientSignals.SafeRelease(signals.ConfigurationUpdate);
        }
    }
}
