namespace SweetLog.Serilog.Common.Data;

public struct ReceivedAck
{
    public long LastSequenceId; // Recorded

    public ulong Bitmap;
    public int BitmapBitCount;
}
