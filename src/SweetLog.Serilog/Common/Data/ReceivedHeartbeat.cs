namespace SweetLog.Serilog.Common.Data;

public struct ReceivedHeartbeat
{
    public long LastSequenceId; // Recorded

    public byte BitmapBitCount;
    public ulong Bitmap;
}
