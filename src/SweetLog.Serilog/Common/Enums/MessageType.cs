namespace SweetLog.Serilog.Common.Enums;

public enum MessageType : byte
{
    None,

    ConfigurationUpdate,
    ConfigurationRequest,
    ConfigurationResponse,

    LogSubmission,
    Acknowledgement,
}
