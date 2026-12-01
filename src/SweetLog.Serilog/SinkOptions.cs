namespace SweetLog.Serilog;

public sealed class SinkOptions
{
    public Uri Uri { get; set; } = new Uri("ws://log:8000");

    public long MaxDiskBufferSize { get; set; } = 1 * 1024 * 1024 * 1024; // 1 Gib
    public long MaxRamBufferSize { get; set; } = 256 * 1024 * 1024; // 256 Mib

    public uint QueueCapacity { get; set; } = 256;
    public uint BatchSize { get; set; } = 1 * 256 * 256; // 65 Kb
    public byte MaxResendingCount { get; set; } = 3; // retry batch sending count

    public TimeSpan FlushInterval { get; set; } =
        TimeSpan.FromSeconds(1);

    public TimeSpan HeartbeatInterval { get; set; } =
        TimeSpan.FromSeconds(5);

    // if not: resended
    public TimeSpan AckAwaitingTime { get; set; } =
        TimeSpan.FromSeconds(10);
}
