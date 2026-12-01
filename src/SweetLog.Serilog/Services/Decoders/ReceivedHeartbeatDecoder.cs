using SweetLog.Serilog.Common.Data;
using System.Buffers.Binary;

namespace SweetLog.Serilog.Services.Decoders;

public sealed class ReceivedHeartbeatDecoder
{
    public ReceivedHeartbeat Decode(ReadOnlySpan<byte> destination)
    {
        var heartbeat = new ReceivedHeartbeat();

        int position = 1;

        heartbeat.LastSequenceId = BinaryPrimitives
            .ReadInt64LittleEndian(destination[position..]);

        position += 8;

        heartbeat.Bitmap = BinaryPrimitives
            .ReadUInt64LittleEndian(destination[position..]);

        position += 8;

        heartbeat.BitmapBitCount = destination[position];

        // position += 1;

        return heartbeat;
    }
}
