using SweetLog.Serilog.Common.Interfaces;
using SweetLog.Serilog.Common.Enums;
using SweetLib.Collections.Unsafe;

namespace SweetLog.Serilog.Services.Receivers;

public sealed class AcknowledgementReceiver : IReceiver
{
    public MessageType Type { get; } = MessageType.Acknowledgement;

    private readonly ClientSignals signals;
    private readonly MessageQueues queues;

    public AcknowledgementReceiver(ClientSignals signals, MessageQueues queues)
    {
        this.signals = signals;
        this.queues = queues;
    }

    public void Receive(UnsafeArray<byte> buffer)
    {
        try
        {
            queues.Acknowledgements.Enqueue(buffer);
        }
        finally
        {
            ClientSignals.SafeRelease(signals.Acknowledgement);
        }
    }
}
