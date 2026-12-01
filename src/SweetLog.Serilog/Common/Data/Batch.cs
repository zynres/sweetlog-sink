using SweetLib.Collections.Unsafe.Array;

namespace SweetLog.Serilog.Common.Data;

public struct Batch
{
    public long Id;
    public byte ResendingCount;

    public UnsafeArray<byte> Bytes;
}
