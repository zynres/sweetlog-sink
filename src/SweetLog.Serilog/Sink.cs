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
        lock (buffer.Sync)
        {
            PreparedLog preparedLog = encoder.GetPreparedLog(logEvent);

            if (preparedLog.Size + buffer.Ram.CurrentBatchBuffer.Length > buffer.Ram.CurrentBatchBuffer.Capacity)
            {
                if (buffer.Ram.CurrentBatchBuffer.Length > 22)
                    buffer.FlushBatch();

                if (preparedLog.Size > buffer.Ram.CurrentBatchBuffer.Capacity)
                    buffer.ResizeBuffer(preparedLog.Size);
            }

            Span<byte> logBuffer = buffer.Ram.CurrentBatchBuffer.AsWritableSpan();

            int position = 0;

            try
            {
                encoder.Encode(in preparedLog, logBuffer, ref position);

                buffer.Ram.CurrentBatchBuffer.Length += (uint)position;

                buffer.Ram.CurrentBatchHeaders.LogsCount++;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception from encoding: {ex}");
                throw;
            }
        }
    }
}
