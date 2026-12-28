using System.Buffers;

namespace PGG.Net.Wire;

/// <summary>
/// Convenience helper for renting pooled byte buffers for hot-path packet encoding.
/// Dispose the returned owner when finished to return memory to <see cref="MemoryPool{T}.Shared"/>.
/// Returned buffers may be larger than requested and may contain unzeroed bytes from previous owners.
/// </summary>
public static class PooledBuffer
{
    /// <summary>Rents a pooled buffer with at least <paramref name="minimumLength"/> bytes.</summary>
    /// <param name="minimumLength">Minimum required capacity in bytes (defaults to 1024).</param>
    /// <returns>An <see cref="IMemoryOwner{T}"/> whose memory must be disposed after use.</returns>
    public static IMemoryOwner<byte> Rent(int minimumLength = 1024) =>
        MemoryPool<byte>.Shared.Rent(minimumLength);
}
