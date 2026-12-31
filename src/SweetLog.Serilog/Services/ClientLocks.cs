using SweetLib.Synchronization.Native;

namespace SweetLog.Serilog.Services;

public sealed class ClientLocks
{
    public readonly NativeSpin CurrentBatch = new();
    public readonly NativeSpin SavedBatches = new();

    public readonly Lock Configuration = new();
}
