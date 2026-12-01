using SweetLog.Serilog.Services.Encoders;
using SweetLog.Serilog.Common.Data;
using SweetLog.Serilog.Buffer;
using Serilog.Events;
using Serilog.Core;

namespace SweetLog.Serilog;

public class Sink : ILogEventSink
{
    private readonly BufferManager buffer;
    private readonly LogEncoder encoder;

    public Sink(BufferManager buffer, LogEncoder encoder)
    {
        this.encoder = encoder;
        this.buffer = buffer;
    }

    public void Emit(LogEvent logEvent)
    {
        PreparedLog preparedLog = encoder.GetPreparedLog(logEvent);

        if (preparedLog.Size + buffer.Ram.CurrentBatchBuffer.Length > buffer.Ram.CurrentBatchBuffer.Capacity)
        {
            buffer.FlushBatch();

            if (preparedLog.Size > buffer.Ram.CurrentBatchBuffer.Capacity)
                buffer.ResizeBuffer(preparedLog.Size);
        }

        Span<byte> logBuffer = buffer.Ram.CurrentBatchBuffer.AsWritableSpan();

        int position = 0;

        Console.WriteLine($"""
            Log.Data:                
             Destination length: {logBuffer.Length},
             position: {position},
             prepared size: {preparedLog.Size}, 
             batch length: {buffer.Ram.CurrentBatchBuffer.Length},
             TraceId: {preparedLog.TraceId?.ToHexString() ?? "null"},
             SpanId: {preparedLog.SpanId?.ToHexString() ?? "null"}
        """);

        try
        {
            encoder.Encode(in preparedLog, logBuffer, ref position);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Exception from encoding: {ex}");
            throw;
        }

        buffer.Ram.CurrentBatchBuffer.Length += (uint)position;

        buffer.Ram.CurrentBatchHeaders.LogsCount++;

        Console.WriteLine($"log writed in batch logs count: {buffer.Ram.CurrentBatchHeaders.LogsCount} and batch length: {buffer.Ram.CurrentBatchBuffer.Length}");
    }
}
