namespace SweetLog.Serilog;

public sealed class SinkOptions
{
    public Uri Uri = new("ws://log:8000");

    public long MaxDiskBufferSize = 1 * 1024 * 1024 * 1024; // 1 Gib
    public long MaxRamBufferSize = 256 * 1024 * 1024; // 256 Mib

    public uint QueueCapacity = 256;
    public uint BatchSize = 1 * 256 * 256; // 65 Kb
    public byte MaxResendingCount = 3; // retry batch sending count

    public TimeSpan FlushInterval =
        TimeSpan.FromSeconds(1);

    // if not: resended
    public TimeSpan AckAwaitingTime =
        TimeSpan.FromSeconds(10);
}
