using System.Buffers;

namespace PGG.Net.Wire;

/// <summary>
/// Convenience helper for renting pooled byte buffers for hot-path packet encoding.
/// Dispose the returned owner when finished to return memory to <see cref="MemoryPool{T}.Shared"/>.
/// </summary>
public static class PooledBuffer
{
    public static IMemoryOwner<byte> Rent(int minimumLength = 1024) =>
        MemoryPool<byte>.Shared.Rent(minimumLength);
}
