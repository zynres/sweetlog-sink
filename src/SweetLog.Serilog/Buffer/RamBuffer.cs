using SweetLib.Collections.Unsafe.Concurrent.Queue;
using SweetLib.Collections.Unsafe.Array;
using SweetLib.Collections.Unsafe.List;
using SweetLog.Serilog.Common.Enums;
using SweetLog.Serilog.Common.Data;
using System.Buffers.Binary;

namespace SweetLog.Serilog.Buffer;

public sealed class RamBuffer
{
    public UnsafeConcurrentQueue<Batch> PendingBatches;
    public UnsafeList<SavedBatch> SavedBatches;
    public uint PendingResendCount;

    public BatchHeaders CurrentBatchHeaders;
    public UnsafeList<byte> CurrentBatchBuffer;

    public RamBuffer(SinkOptions options)
    {
        PendingBatches = new UnsafeConcurrentQueue<Batch>(options.QueueCapacity);
        SavedBatches = new UnsafeList<SavedBatch>(64);

        CurrentBatchBuffer = new UnsafeList<byte>(options.BatchSize);
        CurrentBatchHeaders = new();
    }

    public void Dispose()
    {
        CurrentBatchBuffer.Dispose();
        PendingBatches.Dispose();
        SavedBatches.Dispose();
    }

    public UnsafeArray<byte> SerializeBatch()
    {
        Span<byte> destination = CurrentBatchBuffer.AsSpan();

        CurrentBatchHeaders.Timestamp = DateTime.UtcNow.Ticks;

        int position = 0;

        destination[position] = (byte)MessageType.LogBatch;

        position++;

        destination[position] = 0; // for resendingCount

        position++;

        BinaryPrimitives.WriteInt64LittleEndian(
                destination[position..], CurrentBatchHeaders.Id);

        position += 8;

        BinaryPrimitives.WriteInt64LittleEndian(
            destination[position..], CurrentBatchHeaders.Timestamp);

        position += 8;

        BinaryPrimitives.WriteUInt32LittleEndian(
            destination[position..], CurrentBatchHeaders.LogsCount);

        // position += 4;

        var buffer = new UnsafeArray<byte>(CurrentBatchBuffer.Length);

        CurrentBatchBuffer.CopyTo(ref buffer);

        return buffer;
    }

    public void PrepareBatchForResending(ref SavedBatch saved)
    {
        saved.Timestamp = DateTime.UtcNow;

        Span<byte> destination = saved.Batch.Bytes.AsSpan();

        destination[1] = ++saved.ResendingCount;
    }

    public int FindBatchIndexById(long lastSequenceId)
    {
        int index = (int)Math.Abs(SavedBatches.Get(0).Batch.Id - lastSequenceId);

        if (index < SavedBatches.Length)
        {
            ref SavedBatch saved = ref SavedBatches.Get((uint)index);

            if (saved.Batch.Id > lastSequenceId)
            {
                while (index > 0)
                {
                    index--;

                    saved = ref SavedBatches.Get((uint)index);

                    if (saved.Batch.Id == lastSequenceId)
                        return index;
                }
            }
            else if (saved.Batch.Id < lastSequenceId)
            {
                while (index < SavedBatches.Length)
                {
                    index++;

                    saved = ref SavedBatches.Get((uint)index);

                    if (saved.Batch.Id == lastSequenceId)
                        return index;
                }
            }
            else
            {
                return index;
            }
        }

        for (uint i = 0; i < SavedBatches.Length; i++)
        {
            ref SavedBatch saved = ref SavedBatches.Get(i);

            if (saved.Batch.Id == lastSequenceId)
                return (int)i;
        }

        return -1;
    }

    public void RemoveFirstBatches(ref UnsafeList<SavedBatch> batches, uint length)
    {
        uint oldLength = batches.Length;
        uint newLength = oldLength - length;

        for (uint i = 0; i < length; i++)
        {
            ref var saved = ref batches.Get(i);
            saved.Batch.Bytes.Dispose();
        }

        var span = batches.AsSpan();

        span[(int)length..].CopyTo(span);

        span[(int)newLength..].Clear();

        batches.Length = newLength;
    }

    public void InitializeBatch(long nextBatchId)
    {
        CurrentBatchBuffer.Length = 1  // messageType 
                                  + 1 // resendingCount
                                  + 8 // sequenceId 
                                  + 8 // timestamp
                                  + 4 // logsCount
        ;

        CurrentBatchHeaders.LogsCount = 0;
        CurrentBatchHeaders.Id = nextBatchId;
        CurrentBatchHeaders.IsComplete = false;
    }
}
