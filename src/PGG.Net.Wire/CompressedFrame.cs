using System.Buffers;
using System.IO.Compression;

namespace PGG.Net.Wire;

/// <summary>
/// Brotli-compressed frame wrapper with strict max-decompressed-bytes zip-bomb protection.
/// Wire format: <c>[u8 opCode][u32 uncompressedLengthLE][brotli payload]</c>.
/// Empty payloads are encoded with zero trailing compressed bytes.
/// Source and destination spans must not overlap.
/// </summary>
public static class CompressedFrame
{
    public const byte DefaultOpCode = 0x7E;
    public const int DefaultMaxDecompressedBytes = 1 * 1024 * 1024; // 1 MiB

    /// <summary>Compresses <paramref name="payload"/> using Brotli into <paramref name="destination"/>.</summary>
    public static bool TryEncode(
        Span<byte> destination,
        ReadOnlySpan<byte> payload,
        out int bytesWritten,
        byte opCode = DefaultOpCode,
        int quality = 4,
        int window = 22)
    {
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
    /// Decompresses a Brotli frame into a caller-supplied buffer, enforcing
    /// <paramref name="maxDecompressedBytes"/> and exact declared-length matching.
    /// </summary>
    public static bool TryDecode(
        ReadOnlySpan<byte> source,
        Span<byte> destination,
        out int bytesWritten,
        int maxDecompressedBytes = DefaultMaxDecompressedBytes,
        byte expectedOpCode = DefaultOpCode)
    {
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
    /// Decompresses a Brotli frame incrementally using pooled scratch buffers and allocates the exact
    /// output <c>byte[]</c> only after decompression completes and matches the declared length —
    /// preventing forged-header LOH allocation amplification attacks.
    /// </summary>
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
        int initialSize = (int)Math.Min(targetLen, Math.Max(256L, (long)compressed.Length * 4L));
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
                        return false; // stream tried to expand past declaredLen

                    int nextSize = (int)Math.Min(targetLen, (long)scratch.Length * 2L);
                    if (nextSize <= scratch.Length)
                        return false;

                    byte[] grown = ArrayPool<byte>.Shared.Rent(nextSize);
                    Buffer.BlockCopy(scratch, 0, grown, 0, outPos);
                    ArrayPool<byte>.Shared.Return(scratch);
                    scratch = grown;
                    continue;
                }

                return false; // InvalidData or NeedMoreData with complete input buffer
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(scratch);
        }
    }
}
