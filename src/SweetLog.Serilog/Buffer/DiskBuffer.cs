using SweetLib.Collections.Unsafe.Concurrent.Queue;
using SweetLib.Collections.Unsafe.Array;
using Microsoft.Extensions.Hosting;
using SweetLog.Serilog.Common.Data;
using System.Buffers.Binary;

namespace SweetLog.Serilog.Buffer;

public sealed class DiskBuffer
{
    private readonly string rootPath;

    public DiskBuffer(IHostEnvironment environment)
    {
        rootPath = Path.Combine(environment.ContentRootPath, "buffer");

        Directory.CreateDirectory(rootPath);
    }

    public void Append(string fileName, ReadOnlySpan<byte> buffer)
    {
        string filePath = Path.Combine(rootPath, fileName);

        Console.WriteLine($"Appending bytes to {filePath}");

        using var stream = new FileStream(
            filePath, FileMode.Append, FileAccess.Write, FileShare.Read, 8192, false);

        stream.Write(buffer);

        Console.WriteLine($"File Length: {stream.Length}");
    }

    public void Read(string fileName, ref UnsafeConcurrentQueue<Batch> queue)
    {
        string filePath = Path.Combine(rootPath, fileName);

        if (!File.Exists(filePath))
            return;

        byte[] bytes = File.ReadAllBytes(filePath);

        if (bytes.Length == 0)
            return;

        Console.WriteLine($"Read file: {fileName} bytes length: {bytes.Length}");

        ReadOnlySpan<byte> destination = bytes.AsSpan();
        int position = 0;

        while (position < destination.Length)
        {
            var batch = new Batch();
            int size = 0;

            size++;

            batch.ResendingCount = destination[position + size];

            size++;

            batch.Id = BinaryPrimitives
                .ReadInt64LittleEndian(destination[(position + size)..]);

            size += 8 + 8;

            uint logsCount = BinaryPrimitives.ReadUInt32LittleEndian(
                    destination[(position + size)..]);

            size += 4;

            for (uint i = 0; i < logsCount; i++)
            {
                size += 8 + 16 + 8 + 1;

                int messageByteCount = BinaryPrimitives.ReadInt32LittleEndian(
                    destination[(position + size)..]);

                size += 4 + messageByteCount;

                int exceptionByteCount = BinaryPrimitives.ReadInt32LittleEndian(
                        destination[(position + size)..]);

                size += 4 + exceptionByteCount;

                uint propertiesCount = BinaryPrimitives.ReadUInt32LittleEndian(
                        destination[(position + size)..]);

                size += 4;

                for (uint j = 0; j < propertiesCount; j++)
                {
                    int nameByteCount = BinaryPrimitives.ReadInt32LittleEndian(
                        destination[(position + size)..]);

                    size += 4 + nameByteCount + 1;

                    int valueByteCount = BinaryPrimitives.ReadInt32LittleEndian(
                        destination[(position + size)..]);

                    size += 4 + valueByteCount;
                }
            }

            position += size;
            batch.Bytes = new UnsafeArray<byte>((uint)size);
            bytes.AsSpan(position - size, size).CopyTo(batch.Bytes.AsSpan());

            queue.Enqueue(in batch);
        }

        Console.WriteLine($"Enqued: {queue.Length} batches");

        File.WriteAllBytes(filePath, []);
    }
}
