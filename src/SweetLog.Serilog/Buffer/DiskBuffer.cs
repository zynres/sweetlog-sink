using SweetLib.Collections.Unsafe.Concurrent.Queue;
using SweetLib.Collections.Unsafe.Array;
using Microsoft.Extensions.Hosting;
using SweetLog.Serilog.Common.Data;
using System.Buffers.Binary;
using SweetLog.Serilog.Services.Decoders;

namespace SweetLog.Serilog.Buffer;

public sealed class DiskBuffer
{
    private readonly BatchesDecoder batchesDecoder;
    private readonly string rootPath;

    public DiskBuffer(IHostEnvironment environment, BatchesDecoder batchesDecoder)
    {
        this.batchesDecoder = batchesDecoder;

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

        Console.WriteLine($"File Length: {stream.Length}:bytes");
    }

    public void Read(string fileName, ref UnsafeConcurrentQueue<Batch> queue)
    {
        string filePath = Path.Combine(rootPath, fileName);

        if (!File.Exists(filePath))
            return;

        byte[] bytes = File.ReadAllBytes(filePath);

        if (bytes.Length == 0)
        {
            Console.WriteLine($"{fileName} have no bytes");
            return;
        }

        Console.WriteLine($"Read file: {fileName} length: {bytes.Length}:bytes");

        batchesDecoder.Decode(bytes, ref queue);

        Console.WriteLine($"Enqued to Queue: {queue.Length}:batches");

        File.WriteAllBytes(filePath, []);
    }
}
