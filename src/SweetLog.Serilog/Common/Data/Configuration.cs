namespace SweetLog.Serilog.Common.Data;

public sealed class Configuration
{
    public string ClientName { get; set; } = string.Empty;
    public string License { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;

    public long NextBatchId { get; set; } = 1;
    public int ReadQuantum { get; set; } = 4;
}
