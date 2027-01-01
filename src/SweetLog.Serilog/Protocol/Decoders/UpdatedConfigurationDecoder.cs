using SweetLog.Serilog.Common.Data;
using System.Buffers.Binary;
using System.Text;

namespace SweetLog.Serilog.Protocol.Decoders;

public sealed class UpdatedConfigurationDecoder
{
    public void Decode(ReadOnlySpan<byte> destination, out ConfigurationSnapshot snapshot)
    {
        snapshot = new();

        int position = 1;

        snapshot.NextBatchId = BinaryPrimitives.ReadInt64LittleEndian(
            destination[position..]);

        position += 8;

        int nameByteCount = BinaryPrimitives.ReadInt32LittleEndian(
            destination[position..]);

        position += 4;

        ReadOnlySpan<byte> nameSpan = destination.Slice(position, nameByteCount);

        snapshot.ClientName = Encoding.UTF8.GetString(nameSpan);

        // position += nameByteCount;
    }
}
