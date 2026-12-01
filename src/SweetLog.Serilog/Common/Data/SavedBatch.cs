namespace SweetLog.Serilog.Common.Data;

public struct SavedBatch
{
    public byte ResendingCount;
    public DateTime Timestamp;
    public Batch Batch;
}
