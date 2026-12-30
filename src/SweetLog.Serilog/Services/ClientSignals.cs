namespace SweetLog.Serilog.Services;

public sealed class ClientSignals
{
    public readonly SemaphoreSlim ConfigurationUpdate = new(0, 1);
    public readonly SemaphoreSlim ConfigurationRequest = new(0, 1);
    public readonly SemaphoreSlim Acknowledgement = new(0, 1);
    public readonly SemaphoreSlim BatchAvailable = new(0, 1);

    public static void SafeRelease(SemaphoreSlim signal)
    {
        try
        {
            signal.Release();
        }
        catch (SemaphoreFullException) { }
    }
}
