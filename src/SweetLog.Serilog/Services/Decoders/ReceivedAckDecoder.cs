using SweetLog.Serilog.Common.Data;
using System.Buffers.Binary;

namespace SweetLog.Serilog.Services.Decoders;

public sealed class ReceivedAckDecoder
{
    public ReceivedAck Decode(ReadOnlySpan<byte> destination)
    {
        var heartbeat = new ReceivedAck();

        int position = 1;

        heartbeat.LastSequenceId = BinaryPrimitives
            .ReadInt64LittleEndian(destination[position..]);

        position += 8;

        heartbeat.Bitmap = BinaryPrimitives
            .ReadUInt64LittleEndian(destination[position..]);

        position += 8;

        heartbeat.BitmapBitCount = BinaryPrimitives
            .ReadInt32LittleEndian(destination[position..]);

        // position += 4;

        return heartbeat;
    }
}
