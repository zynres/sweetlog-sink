using SweetLog.Serilog.Messaging.Senders;
using SweetLog.Serilog.Common.Data;
using SweetLib.Collections.Unsafe;
using SweetLog.Serilog.Services;
using SweetLib.Memory.Unsafe;
using System.Net.WebSockets;

namespace SweetLog.Serilog.Buffer;

public sealed unsafe class BufferManager
{
    public readonly DiskBuffer Disk;
    public readonly RamBuffer Ram;

    private readonly ClientConfiguration clientConfig;
    private readonly EmptyBatchSender emptySender;
    private readonly BatchResender batchResender;
    private readonly SinkOptions options;

    private readonly ClientSignals signals;
    private readonly ClientLocks locks;

    public BufferManager(RamBuffer ram, DiskBuffer disk, ClientSignals signals, ClientLocks locks, ClientConfiguration clientConfig, BatchResender batchResender, EmptyBatchSender emptySender, SinkOptions options)
    {
        Disk = disk;
        Ram = ram;

        this.batchResender = batchResender;
        this.clientConfig = clientConfig;
        this.emptySender = emptySender;
        this.signals = signals;
        this.options = options;
        this.locks = locks;

        ram.InitializeBatch(Interlocked.Read(in clientConfig.NextBatchId));
        disk.Read("remained_batches.bin", ref ram.PendingBatches);
    }

    public void FlushBatch()
    {
        EnqueueBatch();

        ClientSignals.SafeRelease(signals.BatchAvailable);
    }

    public void FlushBatchForcibly()
    {
        locks.CurrentBatch.Enter();

        try
        {
            if (Ram.CurrentBatchBuffer.Length <= 22)
                return;

            EnqueueBatch();
        }
        finally
        {
            locks.CurrentBatch.Exit();
        }
    }

    public void ResizeBuffer(int newCapacity)
    {
        // Must to send new configuration with new batch size
        Ram.CurrentBatchBuffer.Dispose();

        newCapacity += 22;

        Ram.CurrentBatchBuffer = new UnsafeList<byte>((uint)newCapacity);

        clientConfig.SetConfiguration();

        Ram.InitializeBatch(Interlocked.Read(in clientConfig.NextBatchId));

        ClientSignals.SafeRelease(signals.ConfigurationRequest);
    }

    private void EnqueueBatch()
    {
        var batch = new Batch()
        {
            Id = Ram.CurrentBatchHeaders.Id,
            ResendingCount = 0,
            Bytes = Ram.SerializeBatch()
        };

        Interlocked.Increment(ref clientConfig.NextBatchId);

        Ram.PendingBatches.Enqueue(batch);

        Ram.InitializeBatch(Interlocked.Read(in clientConfig.NextBatchId));
    }

    public ReadOnlyMemory<byte> DequeueBatch()
    {
        locks.SavedBatches.Enter();

        try
        {
            if (Ram.SavedBatches.Length == 64)
            {
                return ReadOnlyMemory<byte>.Empty;
            }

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

            return ReadOnlyMemory<byte>.Empty;
        }
        finally
        {
            locks.SavedBatches.Exit();
        }
    }

    public void DeleteSavedBatches(in ReceivedAck ack, ClientWebSocket socket, CancellationToken token)
    {
        locks.SavedBatches.Enter();

        try
        {
            if (Ram.SavedBatches.Length == 0)
            {
                Console.WriteLine("""
                    [ReceivedAck]
                      SavedBatches is Empty
                    """);

                return;
            }

            int index = Ram.FindBatchIndexById(ack.LastSequenceId);

            Console.WriteLine($"""
                [ReceivedAck: Deleting Batches]
                  LastSequenceId: {ack.LastSequenceId}
                  Bitmap: {ack.Bitmap}
                  BitmapBitCount: {ack.BitmapBitCount}
                SavedBatches: 
                  Length: {Ram.SavedBatches.Length}
                  FirstId: {Ram.SavedBatches.Get(0).Batch.Id}, 
                  LastId: {Ram.SavedBatches.Get(Ram.SavedBatches.Length - 1).Batch.Id}
                  Index: {index}
                PendingBatches: {Ram.PendingBatches.Length}
                """);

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

                    _ = emptySender.SendAsync(bytes, socket, token);

                    saved.Batch.Bytes.Dispose();

                    savedCount++;
                    continue;
                }

                // batches were not sent or were not received from server
                if (offset >= ack.BitmapBitCount)
                {
                    // must look to sending time and if now - batch sended time > options.AckAwaitingTime = resend
                    TimeSpan period = DateTime.UtcNow - saved.Timestamp;

                    if (period > options.AckAwaitingTime)
                    {
                        batchResender.EnqueueResending(ref saved);

                        Console.WriteLine($"batch was sent {period}:time ago. ResendingCount: {saved.ResendingCount}");
                    }

                    saveBuffer.Add(saved);

                    continue;
                }

                // were not writed batches in database of server
                if ((ack.Bitmap & (1UL << (int)offset)) == 0)
                {
                    batchResender.EnqueueResending(ref saved);

                    saveBuffer.Add(saved);
                }
                else
                {
                    saved.Batch.Bytes.Dispose();
                    deletedCount++;
                }
            }

            Ram.SavedBatches.Dispose();
            Ram.SavedBatches = saveBuffer;

            Console.WriteLine($"""
                Pending Resend Count: {batchResender.PendingResendCount}
                Deleted Count: {deletedCount}
                Saved Count: {savedCount}
                """);
        }
        finally
        {
            locks.SavedBatches.Exit();
        }
    }

    public void SaveRemainedBatches()
    {
        byte isSaved = 0;

        if (Ram.CurrentBatchBuffer.Length > 22)
        {
            var bytes = Ram.SerializeBatch();

            isSaved = 1;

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

        locks.SavedBatches.Enter();

        try
        {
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
        }
        finally
        {
            locks.SavedBatches.Exit();
        }

        if (emptySender.SheduledBatches.Length != 0)
            Disk.Append("remained_batches.bin", emptySender.SheduledBatches.AsSpan());

        Console.WriteLine($"""
            Batches were as marked:
              CurrentBatch: {isSaved}:batch    
              Pending: {Ram.PendingBatches.Length}:batches 
              Saved: {Ram.SavedBatches.Length}:batches
              Appended to disk
            """);
    }

    public void Dispose()
    {
        batchResender.Dispose();
        emptySender.Dispose();
        Ram.Dispose();
    }
}
