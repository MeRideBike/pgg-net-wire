using System.Buffers;
using System.IO.Compression;

namespace PGG.Net.Wire;

/// <summary>
/// Brotli-compressed frame wrapper with strict max-decompressed-bytes zip-bomb protection.
/// Wire format: <c>[u8 opCode][u32 uncompressedLengthLE][brotli payload]</c>.
/// Empty payloads are encoded with zero trailing compressed bytes.
/// Source and destination spans must not overlap. Stateless and thread-safe.
/// </summary>
public static class CompressedFrame
{
    /// <summary>Default wire opcode for Brotli-compressed frames (<c>0x7E</c>).</summary>
    public const byte DefaultOpCode = 0x7E;

    /// <summary>Default maximum allowed decompressed payload size (1 MiB).</summary>
    public const int DefaultMaxDecompressedBytes = 1 * 1024 * 1024;

    private const int InitialScratchCapBytes = 64 * 1024;

    /// <summary>Compresses <paramref name="payload"/> using Brotli into <paramref name="destination"/>.</summary>
    /// <param name="destination">Output buffer span (must not overlap <paramref name="payload"/>).</param>
    /// <param name="payload">Uncompressed input bytes.</param>
    /// <param name="bytesWritten">Total encoded wire bytes when returning <c>true</c>; otherwise <c>0</c>.</param>
    /// <param name="opCode">Leading frame opcode byte.</param>
    /// <param name="quality">Brotli compression quality (<c>0..11</c>).</param>
    /// <param name="window">Brotli sliding window bits (<c>10..24</c>).</param>
    /// <returns><c>true</c> if compression succeeded; otherwise <c>false</c> without modifying the header.</returns>
    /// <exception cref="ArgumentException"><paramref name="payload"/> overlaps <paramref name="destination"/>.</exception>
    public static bool TryEncode(
        Span<byte> destination,
        ReadOnlySpan<byte> payload,
        out int bytesWritten,
        byte opCode = DefaultOpCode,
        int quality = 4,
        int window = 22)
    {
        if (!payload.IsEmpty && payload.Overlaps(destination))
            throw new ArgumentException("Source payload and destination buffer must not overlap.", nameof(destination));

        bytesWritten = 0;
        if (destination.Length < 5 || quality < 0 || quality > 11 || window < 10 || window > 24)
            return false;

        if (payload.Length == 0)
        {
            var empty = new PacketWriter(destination);
            empty.WriteByte(opCode);
            empty.WriteUInt32(0u);
            bytesWritten = empty.Written;
            return true;
        }

        // Compress into output slice before writing header so failed calls leave destination header untouched.
        if (!BrotliEncoder.TryCompress(payload, destination.Slice(5), out var compressedLen, quality, window))
            return false;

        var w = new PacketWriter(destination);
        w.WriteByte(opCode);
        w.WriteUInt32((uint)payload.Length);
        bytesWritten = 5 + compressedLen;
        return true;
    }

    /// <summary>
    /// Decompresses a Brotli frame into a caller-supplied buffer (zero heap allocation), enforcing
    /// <paramref name="maxDecompressedBytes"/> and exact declared-length matching.
    /// </summary>
    /// <param name="source">Encoded compressed frame bytes (must not overlap <paramref name="destination"/>).</param>
    /// <param name="destination">Output buffer span receiving decompressed bytes.</param>
    /// <param name="bytesWritten">Decompressed byte count when returning <c>true</c>; otherwise <c>0</c>.</param>
    /// <param name="maxDecompressedBytes">Maximum allowed decompressed size in bytes.</param>
    /// <param name="expectedOpCode">Expected leading frame opcode byte.</param>
    /// <returns><c>true</c> if valid and decompressed completely; otherwise <c>false</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="source"/> overlaps <paramref name="destination"/>.</exception>
    public static bool TryDecode(
        ReadOnlySpan<byte> source,
        Span<byte> destination,
        out int bytesWritten,
        int maxDecompressedBytes = DefaultMaxDecompressedBytes,
        byte expectedOpCode = DefaultOpCode)
    {
        if (!source.IsEmpty && source.Overlaps(destination))
            throw new ArgumentException("Source frame and destination buffer must not overlap.", nameof(destination));

        bytesWritten = 0;
        if (maxDecompressedBytes < 0 || source.Length < 5 || source[0] != expectedOpCode)
            return false;

        var r = new PacketReader(source.Slice(1));
        if (!r.TryReadUInt32(out var declaredLen))
            return false;

        if (declaredLen > (uint)maxDecompressedBytes || declaredLen > (uint)destination.Length)
            return false;

        var compressed = source.Slice(5);
        if (declaredLen == 0)
            return compressed.Length == 0;
        if (compressed.Length == 0)
            return false;

        using var decoder = new BrotliDecoder();
        var status = decoder.Decompress(
            compressed,
            destination.Slice(0, (int)declaredLen),
            out var consumed,
            out var written);

        if (status != OperationStatus.Done || consumed != compressed.Length || written != (int)declaredLen)
            return false;

        bytesWritten = written;
        return true;
    }

    /// <summary>
    /// Decompresses a Brotli frame incrementally using pooled scratch buffers (starting at most 64 KiB
    /// and cleared on return) and allocates the exact output <c>byte[]</c> only after decompression
    /// completes and matches the declared length — preventing forged-header LOH allocation amplification attacks.
    /// </summary>
    /// <param name="source">Encoded compressed frame bytes.</param>
    /// <param name="result">Newly allocated exact-length decompressed array when returning <c>true</c>; otherwise <see cref="Array.Empty{T}"/>.</param>
    /// <param name="maxDecompressedBytes">Maximum allowed decompressed size in bytes.</param>
    /// <param name="expectedOpCode">Expected leading frame opcode byte.</param>
    /// <returns><c>true</c> if valid and decompressed completely; otherwise <c>false</c>.</returns>
    public static bool TryDecodeToArray(
        ReadOnlySpan<byte> source,
        out byte[] result,
        int maxDecompressedBytes = DefaultMaxDecompressedBytes,
        byte expectedOpCode = DefaultOpCode)
    {
        result = Array.Empty<byte>();
        if (maxDecompressedBytes < 0 || source.Length < 5 || source[0] != expectedOpCode)
            return false;

        var r = new PacketReader(source.Slice(1));
        if (!r.TryReadUInt32(out var declaredLen))
            return false;

        int effectiveCap = Math.Min(maxDecompressedBytes, Array.MaxLength);
        if (declaredLen > (uint)effectiveCap)
            return false;

        var compressed = source.Slice(5);
        if (declaredLen == 0)
            return compressed.Length == 0;
        if (compressed.Length == 0)
            return false;

        int targetLen = (int)declaredLen;
        int initialSize = (int)Math.Min(targetLen, Math.Min(InitialScratchCapBytes, Math.Max(256L, (long)compressed.Length * 4L)));
        byte[] scratch = ArrayPool<byte>.Shared.Rent(initialSize);

        try
        {
            using var decoder = new BrotliDecoder();
            int inPos = 0;
            int outPos = 0;

            while (true)
            {
                int remainingOut = targetLen - outPos;
                int chunkCap = Math.Min(scratch.Length - outPos, remainingOut);
                var status = decoder.Decompress(
                    compressed.Slice(inPos),
                    scratch.AsSpan(outPos, chunkCap),
                    out int consumed,
                    out int written);

                inPos += consumed;
                outPos += written;

                if (status == OperationStatus.Done)
                {
                    if (inPos != compressed.Length || outPos != targetLen)
                        return false;

                    result = new byte[targetLen];
                    Buffer.BlockCopy(scratch, 0, result, 0, targetLen);
                    return true;
                }

                if (status == OperationStatus.DestinationTooSmall)
                {
                    if (outPos >= targetLen)
                        return false;

                    int nextSize = (int)Math.Min(targetLen, (long)scratch.Length * 2L);
                    if (nextSize <= scratch.Length)
                        return false;

                    byte[] grown = ArrayPool<byte>.Shared.Rent(nextSize);
                    Buffer.BlockCopy(scratch, 0, grown, 0, outPos);
                    ArrayPool<byte>.Shared.Return(scratch, clearArray: true);
                    scratch = grown;
                    continue;
                }

                return false;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(scratch, clearArray: true);
        }
    }
}
