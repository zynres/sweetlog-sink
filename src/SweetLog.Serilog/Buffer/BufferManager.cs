using SweetLog.Serilog.Services.Senders;
using SweetLib.Collections.Unsafe.Array;
using SweetLib.Collections.Unsafe.List;
using SweetLog.Serilog.Common.Data;
using SweetLib.Collections.Unsafe;
using SweetLog.Serilog.Services;

namespace SweetLog.Serilog.Buffer;

public sealed unsafe class BufferManager
{
    public readonly DiskBuffer Disk;
    public readonly RamBuffer Ram;

    private readonly ConfigurationManager configurationManager;
    private readonly BatchSender batchSender;
    private readonly SinkOptions options;

    public BufferManager(RamBuffer ram, DiskBuffer disk, ConfigurationManager configurationManager, BatchSender batchSender, SinkOptions options)
    {
        Disk = disk;
        Ram = ram;

        this.configurationManager = configurationManager;
        this.batchSender = batchSender;
        this.options = options;

        ram.InitializeBatch(configurationManager.Data.NextBatchId + 1);
        disk.Read("remained_batches.bin", ref ram.PendingBatches);
    }

    public void FlushBatch()
    {
        if (Ram.CurrentBatchBuffer.Length > 22)
        {
            Console.WriteLine($"Batch: {Ram.CurrentBatchBuffer.Length}:bytes is enquing to PendingBatches: {Ram.PendingBatches.Length}");

            EnqueueBatch();
        }
    }

    public void ResizeBuffer(int newCapacity)
    {
        Ram.CurrentBatchBuffer.Dispose();

        Ram.CurrentBatchBuffer = new UnsafeList<byte>((uint)newCapacity + 22);

        Ram.InitializeBatch(configurationManager.Data.NextBatchId + 1);
    }

    private void EnqueueBatch()
    {
        var batch = new Batch()
        {
            Id = Ram.CurrentBatchHeaders.Id,
            ResendingCount = 0,
            Bytes = Ram.SerializeBatch()
        };

        configurationManager.Data.NextBatchId++;

        Ram.PendingBatches.Enqueue(batch);

        Ram.InitializeBatch(configurationManager.Data.NextBatchId + 1);
    }

    public Memory<byte> DequeueBatch()
    {
        if (Ram.SavedBatches.Length == 64)
            return null;

        if (Ram.PendingBatches.TryDequeue(out Batch batch))
        {
            var saved = new SavedBatch()
            {
                ResendingCount = batch.ResendingCount,
                Timestamp = DateTime.UtcNow,
                Batch = batch
            };
            Ram.SavedBatches.Add(saved);

            var memoryManager = new UnmanagedMemoryManager<byte>(batch.Bytes.Data, (int)batch.Bytes.Length);

            return memoryManager.Memory;
        }
        else if (Ram.CurrentBatchBuffer.Length > 22)
        {
            EnqueueBatch();

            if (Ram.PendingBatches.TryDequeue(out Batch enquedBatch))
            {
                var saved = new SavedBatch()
                {
                    ResendingCount = batch.ResendingCount,
                    Timestamp = DateTime.UtcNow,
                    Batch = enquedBatch,
                };
                Ram.SavedBatches.Add(saved);

                var memoryManager = new UnmanagedMemoryManager<byte>(enquedBatch.Bytes.Data, (int)enquedBatch.Bytes.Length);

                return memoryManager.Memory;
            }

            return null;
        }

        return null;
    }

    public void DeleteSavedBatches(in ReceivedHeartbeat ack, CancellationToken token)
    {
        if (Ram.SavedBatches.Length == 0)
        {
            Console.WriteLine("SavedBatches is Empty");

            return;
        }

        int index = Ram.FindBatchIndexById(ack.LastSequenceId);

        Console.WriteLine($"SavedBatches Length: {Ram.SavedBatches.Length}");
        Console.WriteLine($"Index: {index}");

        int deletedCount = 0;

        if (index != -1)
        {
            Ram.RemoveFirstBatches(ref Ram.SavedBatches, (uint)index + 1);

            deletedCount += index + 1;

            if (Ram.SavedBatches.Length == 0)
            {
                Console.WriteLine($"Deleted Count: {deletedCount}");
                return;
            }
        }

        int savedCount = 0;
        var saveBuffer = new UnsafeList<SavedBatch>(64);

        for (uint i = 0; i < Ram.SavedBatches.Length; i++)
        {
            ref SavedBatch saved = ref Ram.SavedBatches.Get(i);

            // -1 for converting offset to bit mask: 0 == first bit in bitmap
            long offset = saved.Batch.Id - ack.LastSequenceId - 1;

            // checking batch before LastSequenceId or same
            if (offset < 0)
            {
                saved.Batch.Bytes.Dispose();
                deletedCount++;
                continue;
            }

            // saving batch in disk and sending batch headers with resendingCount: 4 and logsCount: 0
            if (saved.ResendingCount >= options.MaxResendingCount)
            {
                var bytes = new UnsafeArray<byte>(22); // batch headers length

                System.Buffer.MemoryCopy(
                    saved.Batch.Bytes.Data, bytes.Data, 22, 18);

                Disk.Append("unconfirmed_batches.bin", saved.Batch.Bytes.AsSpan());

                _ = batchSender.SendAsync(bytes, token);

                saved.Batch.Bytes.Dispose();

                savedCount++;
                continue;
            }

            // batches were not sent or were not received from server
            if (offset >= ack.BitmapBitCount)
            {
                // must look to sending time and if > options.AckAwaitingTime
                TimeSpan period = DateTime.UtcNow - saved.Timestamp;

                if (period > options.AckAwaitingTime)
                {
                    Ram.PrepareBatchForResending(ref saved);

                    Console.WriteLine($"batch was sent {period}:time ago. ResendingCount: {saved.ResendingCount}");

                    Ram.PendingResendCount++;
                }

                saveBuffer.Add(saved);

                continue;
            }

            // were not writed batches in database of server
            if ((ack.Bitmap & (1UL << (int)offset)) == 0)
            {
                Ram.PrepareBatchForResending(ref saved);

                saveBuffer.Add(saved);

                Ram.PendingResendCount++;
            }
            else
            {
                saved.Batch.Bytes.Dispose();
                deletedCount++;
            }
        }

        Ram.SavedBatches.Dispose();
        Ram.SavedBatches = saveBuffer;

        Console.WriteLine($"Pending Resend Count: {Ram.PendingResendCount}");
        Console.WriteLine($"Deleted Count: {deletedCount}");
        Console.WriteLine($"Saved Count: {savedCount}");
    }


    public void SaveRemainedBatches()
    {
        if (Ram.CurrentBatchBuffer.Length > 22)
        {
            var bytes = Ram.SerializeBatch();

            try
            {
                Disk.Append("remained_batches.bin", bytes.AsSpan());
            }
            finally
            {
                bytes.Dispose();
            }
        }

        for (uint i = 0; i < Ram.PendingBatches.Length; i++)
        {
            uint index = (Ram.PendingBatches.Read + i) % Ram.PendingBatches.Capacity;

            ref var batch = ref Ram.PendingBatches.Data[index];

            try
            {
                Disk.Append("remained_batches.bin", batch.Bytes.AsSpan());
            }
            finally
            {
                batch.Bytes.Dispose();
            }
        }

        for (uint i = 0; i < Ram.SavedBatches.Length; i++)
        {
            ref var saved = ref Ram.SavedBatches[i].Batch;

            try
            {
                Disk.Append("remained_batches.bin", saved.Bytes.AsSpan());
            }
            finally
            {
                saved.Bytes.Dispose();
            }
        }

        if (batchSender.SheduledBatches.Length != 0)
            Disk.Append("remained_batches.bin", batchSender.SheduledBatches.AsSpan());

        Console.WriteLine($@"Batches were as marked:
            Pending: {Ram.PendingBatches.Length}:batches 
            Saved: {Ram.SavedBatches.Length}:batches
            Appended to disk");
    }

    public void Dispose()
    {
        batchSender.SheduledBatches.Dispose();
        configurationManager.Dispose();
        Ram.Dispose();
    }
}
