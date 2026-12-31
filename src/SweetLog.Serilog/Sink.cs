using SweetLog.Serilog.Protocol.Encoders;
using SweetLog.Serilog.Common.Data;
using SweetLog.Serilog.Buffer;
using Serilog.Events;
using Serilog.Core;
using SweetLog.Serilog.Services;

namespace SweetLog.Serilog;

public class Sink : ILogEventSink
{
    private readonly BufferManager buffer;
    private readonly ClientLocks locks;
    private readonly LogEncoder encoder;

    public Sink(BufferManager buffer, LogEncoder encoder, ClientLocks locks)
    {
        this.encoder = encoder;
        this.buffer = buffer;
        this.locks = locks;
    }

    public void Emit(LogEvent logEvent)
    {
        locks.CurrentBatch.Enter();

        try
        {
            PreparedLog preparedLog = encoder.GetPreparedLog(logEvent);

            if (preparedLog.Size + buffer.Ram.CurrentBatchBuffer.Length > buffer.Ram.CurrentBatchBuffer.Capacity)
            {
                if (buffer.Ram.CurrentBatchBuffer.Length > 22)
                    buffer.FlushBatch();

                if (preparedLog.Size > buffer.Ram.CurrentBatchBuffer.Capacity)
                    buffer.ResizeBuffer((uint)preparedLog.Size);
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
        finally
        {
            locks.CurrentBatch.Exit();
        }
    }
}
