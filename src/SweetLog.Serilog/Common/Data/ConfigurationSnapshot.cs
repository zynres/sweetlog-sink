namespace SweetLog.Serilog.Common.Data;

public struct ConfigurationSnapshot
{
    public string ClientName;
    public string License;
    public string ApiKey;

    public long NextBatchId;
    public int ReadQuantum;
    public uint BatchSize;
}
