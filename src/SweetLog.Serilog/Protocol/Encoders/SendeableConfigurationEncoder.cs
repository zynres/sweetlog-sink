using SweetLog.Serilog.Common.Enums;
using SweetLog.Serilog.Common.Data;
using System.Buffers.Binary;
using System.Text;

namespace SweetLog.Serilog.Protocol.Encoders;

public sealed class SendeableConfigurationEncoder
{
    private readonly SinkOptions options;

    public SendeableConfigurationEncoder(SinkOptions options)
    {
        this.options = options;
    }

    public uint CalculateSize(in Configuration configuration, out int clientName, out int apiKey)
    {
        clientName = string.IsNullOrEmpty(configuration.ClientName) == true ? 0 : Encoding.UTF8.GetByteCount(configuration.ClientName);
        apiKey = string.IsNullOrEmpty(configuration.ApiKey) == true ? 0 : Encoding.UTF8.GetByteCount(configuration.ApiKey);

        int size = 1 + // MessageType
                   4 + // clientNameByteCount
                   clientName +
                   4 + // apiKeyByteCount
                   apiKey +
                   4 + // batchSize
                   1 + // maxResendingCount
                   4;  // readQuantum

        return (uint)size;
    }

    public void Encode(Span<byte> destination, in Configuration configuration, int clientNameByteCount, int apiKeyByteCount)
    {
        int position = 0;

        destination[position] = (byte)MessageType.ConfigurationResponse;

        position++;

        BinaryPrimitives.WriteInt32LittleEndian(
            destination[position..], clientNameByteCount);

        position += 4;

        if (clientNameByteCount > 0)
        {
            Encoding.UTF8.GetBytes(configuration.ClientName, destination[position..]);

            position += clientNameByteCount;
        }

        BinaryPrimitives.WriteInt32LittleEndian(
            destination[position..], apiKeyByteCount);

        position += 4;

        if (apiKeyByteCount > 0)
        {
            Encoding.UTF8.GetBytes(configuration.ApiKey, destination[position..]);

            position += apiKeyByteCount;
        }

        BinaryPrimitives.WriteUInt32LittleEndian(
            destination[position..], options.BatchSize);

        position += 4;

        destination[position] = options.MaxResendingCount;

        position++;

        BinaryPrimitives.WriteInt32LittleEndian(
            destination[position..], configuration.ReadQuantum);

        // position += 4;
    }
}
