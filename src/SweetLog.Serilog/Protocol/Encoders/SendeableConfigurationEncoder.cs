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

    public uint CalculateSize(in ConfigurationSnapshot snapshot, out int clientName, out int apiKey)
    {
        clientName = string.IsNullOrEmpty(snapshot.ClientName) == true ? 0 : Encoding.UTF8.GetByteCount(snapshot.ClientName);
        apiKey = string.IsNullOrEmpty(snapshot.ApiKey) == true ? 0 : Encoding.UTF8.GetByteCount(snapshot.ApiKey);

        int size = 1 + // MessageType
                   1 + // maxResendingCount
                   8 + // NextBatchId
                   4 + // batchSize
                   4 + // readQuantum
                   4 + // clientNameByteCount
                   clientName +
                   4 + // apiKeyByteCount
                   apiKey;

        return (uint)size;
    }

    public void Encode(Span<byte> destination, in ConfigurationSnapshot snapshot, int clientNameByteCount, int apiKeyByteCount)
    {
        int position = 0;

        destination[position] = (byte)MessageType.ConfigurationResponse;
        position++;

        destination[position] = options.MaxResendingCount;
        position++;

        BinaryPrimitives.WriteInt64LittleEndian(
            destination[position..], snapshot.NextBatchId);

        position += 8;

        BinaryPrimitives.WriteUInt32LittleEndian(
            destination[position..], snapshot.BatchSize);

        position += 4;

        BinaryPrimitives.WriteInt32LittleEndian(
            destination[position..], snapshot.ReadQuantum);

        position += 4;

        BinaryPrimitives.WriteInt32LittleEndian(
            destination[position..], clientNameByteCount);

        position += 4;

        if (clientNameByteCount > 0)
        {
            Encoding.UTF8.GetBytes(snapshot.ClientName, destination[position..]);

            position += clientNameByteCount;
        }

        BinaryPrimitives.WriteInt32LittleEndian(
            destination[position..], apiKeyByteCount);

        position += 4;

        if (apiKeyByteCount > 0)
        {
            Encoding.UTF8.GetBytes(snapshot.ApiKey, destination[position..]);

            // position += apiKeyByteCount;
        }
    }
}
