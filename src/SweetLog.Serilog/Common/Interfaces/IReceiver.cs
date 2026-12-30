using SweetLog.Serilog.Common.Enums;
using SweetLib.Collections.Unsafe;

namespace SweetLog.Serilog.Common.Interfaces;

public interface IReceiver
{
    public MessageType Type { get; }

    public void Receive(UnsafeArray<byte> bytes);
}
