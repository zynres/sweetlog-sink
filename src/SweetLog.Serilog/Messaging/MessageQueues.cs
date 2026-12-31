using SweetLib.Collections.Unsafe.Concurrent;
using SweetLib.Collections.Unsafe;

namespace SweetLog.Serilog.Messaging;

public sealed class MessageQueues
{
    public readonly UnsafeConcurrentQueue<UnsafeArray<byte>> ConfigurationUpdates = new(2);
    public readonly UnsafeConcurrentQueue<UnsafeArray<byte>> Acknowledgements = new(4);

    public unsafe void Dispose()
    {
        for (uint i = 0; i < ConfigurationUpdates.Length; i++)
        {
            uint index = (ConfigurationUpdates.Read + i) % ConfigurationUpdates.Capacity;
            ConfigurationUpdates.Data[index].Dispose();
        }

        for (uint i = 0; i < Acknowledgements.Length; i++)
        {
            uint index = (Acknowledgements.Read + 1) % Acknowledgements.Capacity;
            Acknowledgements.Data[index].Dispose();
        }

        ConfigurationUpdates.Dispose();
        Acknowledgements.Dispose();
    }
}
