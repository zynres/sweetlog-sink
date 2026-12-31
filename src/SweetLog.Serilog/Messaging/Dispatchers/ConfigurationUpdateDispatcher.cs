using SweetLog.Serilog.Common.Interfaces;
using SweetLog.Serilog.Common.Enums;
using SweetLib.Collections.Unsafe;
using SweetLog.Serilog.Services;

namespace SweetLog.Serilog.Messaging.Dispatchers;

public sealed class ConfigurationUpdateDispatcher : IMessageDispatcher
{
    public MessageType Type { get; } = MessageType.ConfigurationUpdate;

    private readonly ClientSignals signals;
    private readonly MessageQueues queues;

    public ConfigurationUpdateDispatcher(ClientSignals signals, MessageQueues queues)
    {
        this.signals = signals;
        this.queues = queues;
    }

    public void Dispatch(in UnsafeList<byte> bytes)
    {
        try
        {
            var buffer = new UnsafeArray<byte>(bytes.Length);
            bytes.CopyTo(ref buffer);

            queues.ConfigurationUpdates.Enqueue(buffer);
        }
        finally
        {
            ClientSignals.SafeRelease(signals.ConfigurationUpdate);
        }
    }
}
