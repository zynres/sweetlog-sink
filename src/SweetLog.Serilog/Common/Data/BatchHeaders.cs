namespace SweetLog.Serilog.Common.Data;

public struct BatchHeaders
{
    public long Id;

    public long Timestamp;
    public uint LogsCount;

    public bool IsComplete;
}
