using System.Net.WebSockets;
using SweetLog.Serilog.Common.Enums;

namespace SweetLog.Serilog.Common.Interfaces;

public interface IReceiver
{
    public MessageType Type { get; set; }

    public Task Receive(ReadOnlySpan<byte> destination, ClientWebSocket client, CancellationToken token);
}
