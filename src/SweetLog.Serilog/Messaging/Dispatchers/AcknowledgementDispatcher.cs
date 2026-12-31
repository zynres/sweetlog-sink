using SweetLog.Serilog.Common.Interfaces;
using SweetLog.Serilog.Common.Enums;
using SweetLib.Collections.Unsafe;
using SweetLog.Serilog.Services;

namespace SweetLog.Serilog.Messaging.Dispatchers;

public sealed class AcknowledgementDispatcher : IMessageDispatcher
{
    public MessageType Type { get; } = MessageType.Acknowledgement;

    private readonly ClientSignals signals;
    private readonly MessageQueues queues;

    public AcknowledgementDispatcher(ClientSignals signals, MessageQueues queues)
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

            queues.Acknowledgements.Enqueue(buffer);
        }
        finally
        {
            ClientSignals.SafeRelease(signals.Acknowledgement);
        }
    }
}
