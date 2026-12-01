using SweetLib.Collections.Unsafe.Text;
using SweetLog.Serilog.Common.Data;
using System.Buffers.Binary;
using System.Text;

namespace SweetLog.Serilog.Services.Decoders;

public sealed class UpdatedConfigurationDecoder
{
    public void Decode(ReadOnlySpan<byte> destination, Configuration configuration)
    {
        int position = 1;

        int nameByteCount = BinaryPrimitives.ReadInt32LittleEndian(
            destination[position..]);

        position += 4;

        ReadOnlySpan<byte> nameSpan = destination.Slice(position, nameByteCount);

        configuration.ClientName = Encoding.UTF8.GetString(nameSpan);

        // position += nameByteCount;
    }
}
