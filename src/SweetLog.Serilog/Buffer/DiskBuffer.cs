using SweetLib.Collections.Unsafe.Concurrent;
using SweetLog.Serilog.Protocol.Decoders;
using Microsoft.Extensions.Hosting;
using SweetLog.Serilog.Common.Data;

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

        using var stream = new FileStream(
            filePath, FileMode.Append, FileAccess.Write, FileShare.Read, 8192, false);

        stream.Write(buffer);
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

        batchesDecoder.Decode(bytes.AsSpan(), ref queue);

        File.WriteAllBytes(filePath, []);
    }
}
