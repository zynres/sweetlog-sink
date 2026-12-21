namespace SweetLog.Serilog.Common.Enums;

public enum MessageType : byte
{
    None,
    AskConf,
    UpdateConf,
    LogBatch,
    Acknowledge,
}
