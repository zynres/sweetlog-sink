using SweetLog.Serilog.Common.Enums;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Common.Interfaces;

public interface IReceiver
{
    public MessageType Type { get; set; }

    public Task Receive(ReadOnlySpan<byte> destination, ClientWebSocket client, CancellationToken token);
}
