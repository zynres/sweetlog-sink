using SweetLog.Serilog.Common.Enums;
using SweetLib.Collections.Unsafe;

namespace SweetLog.Serilog.Common.Interfaces;

public interface IMessageDispatcher
{
    public MessageType Type { get; }

    public void Dispatch(in UnsafeList<byte> bytes);
}
