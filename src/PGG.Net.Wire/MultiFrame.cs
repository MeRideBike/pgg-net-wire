namespace PGG.Net.Wire;

/// <summary>
/// Batch frame packer and zero-allocation span decoder.
/// Wire format: <c>[u8 opCode][ [u16 length][subframe bytes] ... ]</c>.
/// Stateless and thread-safe.
/// </summary>
public static class MultiFrame
{
    /// <summary>Default wire opcode for multi-frame batches (<c>0x7F</c>).</summary>
    public const byte DefaultOpCode = 0x7F;

    /// <summary>Callback invoked for each decoded subframe span during <see cref="TryDecode(ReadOnlySpan{byte}, ReadOnlySpanAction, out int, byte, bool)"/>.</summary>
    /// <param name="subframe">Zero-copy span view of one decoded subframe.</param>
    public delegate void ReadOnlySpanAction(ReadOnlySpan<byte> subframe);

    /// <summary>Encodes an array of subframes into <paramref name="destination"/>, validating all invariants before writing.</summary>
    /// <param name="destination">Output buffer span.</param>
    /// <param name="subframes">Subframe payloads to pack.</param>
    /// <param name="opCode">Leading batch opcode byte.</param>
    /// <param name="requireNonZeroFirstByte">When <c>true</c>, each subframe must begin with a non-zero opcode byte.</param>
    /// <returns>Total number of bytes written to <paramref name="destination"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="subframes"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">A subframe is empty, exceeds 65535 bytes, violates <paramref name="requireNonZeroFirstByte"/>, or total encoded length overflows <see cref="int.MaxValue"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="destination"/> is too small.</exception>
    public static int Encode(
        Span<byte> destination,
        ReadOnlyMemory<byte>[] subframes,
        byte opCode = DefaultOpCode,
        bool requireNonZeroFirstByte = true)
    {
        ArgumentNullException.ThrowIfNull(subframes);
        return Encode(destination, subframes.AsSpan(), opCode, requireNonZeroFirstByte);
    }

    /// <summary>Encodes a span of subframes into <paramref name="destination"/>, validating all invariants before writing.</summary>
    /// <param name="destination">Output buffer span.</param>
    /// <param name="subframes">Subframe payloads to pack.</param>
    /// <param name="opCode">Leading batch opcode byte.</param>
    /// <param name="requireNonZeroFirstByte">When <c>true</c>, each subframe must begin with a non-zero opcode byte.</param>
    /// <returns>Total number of bytes written to <paramref name="destination"/>.</returns>
    /// <exception cref="ArgumentException">A subframe is empty, exceeds 65535 bytes, violates <paramref name="requireNonZeroFirstByte"/>, or total encoded length overflows <see cref="int.MaxValue"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="destination"/> is too small.</exception>
    public static int Encode(
        Span<byte> destination,
        ReadOnlySpan<ReadOnlyMemory<byte>> subframes,
        byte opCode = DefaultOpCode,
        bool requireNonZeroFirstByte = true)
    {
        if (!TryComputeEncodedLength(subframes, requireNonZeroFirstByte, out int totalBytes, out string? error))
            throw new ArgumentException(error, nameof(subframes));

        if (totalBytes > destination.Length)
            throw new InvalidOperationException("Destination buffer capacity exceeded.");

        return WriteValidated(destination, subframes, opCode);
    }

    /// <summary>Attempts to encode an array of subframes into <paramref name="destination"/> without throwing on invalid sizes or capacity overflow.</summary>
    /// <param name="destination">Output buffer span.</param>
    /// <param name="subframes">Subframe payloads to pack.</param>
    /// <param name="bytesWritten">Total bytes written when returning <c>true</c>; otherwise <c>0</c>.</param>
    /// <param name="opCode">Leading batch opcode byte.</param>
    /// <param name="requireNonZeroFirstByte">When <c>true</c>, each subframe must begin with a non-zero opcode byte.</param>
    /// <returns><c>true</c> if encoded cleanly; otherwise <c>false</c> without mutating <paramref name="destination"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="subframes"/> is <c>null</c>.</exception>
    public static bool TryEncode(
        Span<byte> destination,
        ReadOnlyMemory<byte>[] subframes,
        out int bytesWritten,
        byte opCode = DefaultOpCode,
        bool requireNonZeroFirstByte = true)
    {
        ArgumentNullException.ThrowIfNull(subframes);
        return TryEncode(destination, subframes.AsSpan(), out bytesWritten, opCode, requireNonZeroFirstByte);
    }

    /// <summary>Attempts to encode a span of subframes into <paramref name="destination"/> without throwing on invalid sizes or capacity overflow.</summary>
    /// <param name="destination">Output buffer span.</param>
    /// <param name="subframes">Subframe payloads to pack.</param>
    /// <param name="bytesWritten">Total bytes written when returning <c>true</c>; otherwise <c>0</c>.</param>
    /// <param name="opCode">Leading batch opcode byte.</param>
    /// <param name="requireNonZeroFirstByte">When <c>true</c>, each subframe must begin with a non-zero opcode byte.</param>
    /// <returns><c>true</c> if encoded cleanly; otherwise <c>false</c> without mutating <paramref name="destination"/>.</returns>
    public static bool TryEncode(
        Span<byte> destination,
        ReadOnlySpan<ReadOnlyMemory<byte>> subframes,
        out int bytesWritten,
        byte opCode = DefaultOpCode,
        bool requireNonZeroFirstByte = true)
    {
        bytesWritten = 0;
        if (!TryComputeEncodedLength(subframes, requireNonZeroFirstByte, out int totalBytes, out _) || totalBytes > destination.Length)
            return false;

        bytesWritten = WriteValidated(destination, subframes, opCode);
        return true;
    }

    /// <summary>
    /// Decodes a batched frame and invokes <paramref name="onSubframe"/> with copied <see cref="ReadOnlyMemory{T}"/> slices
    /// (allocates one <c>byte[]</c> per subframe). Validates the entire batch before invoking any callback.
    /// </summary>
    /// <param name="source">Encoded multi-frame bytes.</param>
    /// <param name="onSubframe">Callback receiving each copied subframe payload.</param>
    /// <param name="expectedOpCode">Expected leading batch opcode.</param>
    /// <param name="requireNonZeroFirstByte">When <c>true</c>, rejects subframes starting with <c>0x00</c>.</param>
    /// <returns>Number of decoded subframes.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="onSubframe"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Frame header or any subframe is malformed.</exception>
    public static int Decode(
        ReadOnlySpan<byte> source,
        Action<ReadOnlyMemory<byte>> onSubframe,
        byte expectedOpCode = DefaultOpCode,
        bool requireNonZeroFirstByte = true)
    {
        ArgumentNullException.ThrowIfNull(onSubframe);
        if (source.Length < 1) throw new ArgumentException("Frame is empty.", nameof(source));
        if (source[0] != expectedOpCode) throw new ArgumentException($"Expected opcode 0x{expectedOpCode:X2}.", nameof(source));

        var validator = new PacketReader(source.Slice(1));
        while (validator.Remaining > 0)
        {
            if (!validator.TryReadUInt16(out var len) || len == 0 || !validator.TryReadBytes(len, out var slice))
                throw new ArgumentException("Malformed subframe length.", nameof(source));
            if (requireNonZeroFirstByte && slice[0] == 0)
                throw new ArgumentException("Subframe missing non-zero opcode.", nameof(source));
        }

        var r = new PacketReader(source.Slice(1));
        int count = 0;
        while (r.Remaining > 0)
        {
            var len = r.ReadUInt16();
            onSubframe(r.ReadBytes(len).ToArray());
            count++;
        }

        return count;
    }

    /// <summary>
    /// Zero-allocation decoder that invokes <paramref name="onSubframe"/> directly on sliced spans
    /// from <paramref name="source"/>. Validates the full batch before invoking any callback.
    /// Returns <c>false</c> on malformed wire frames without throwing.
    /// </summary>
    /// <param name="source">Encoded multi-frame bytes.</param>
    /// <param name="onSubframe">Callback receiving each subframe span.</param>
    /// <param name="frameCount">Number of decoded subframes when returning <c>true</c>; otherwise <c>0</c>.</param>
    /// <param name="expectedOpCode">Expected leading batch opcode.</param>
    /// <param name="requireNonZeroFirstByte">When <c>true</c>, rejects subframes starting with <c>0x00</c>.</param>
    /// <returns><c>true</c> if the full batch was valid and dispatched; otherwise <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="onSubframe"/> is <c>null</c>.</exception>
    public static bool TryDecode(
        ReadOnlySpan<byte> source,
        ReadOnlySpanAction onSubframe,
        out int frameCount,
        byte expectedOpCode = DefaultOpCode,
        bool requireNonZeroFirstByte = true)
    {
        ArgumentNullException.ThrowIfNull(onSubframe);
        frameCount = 0;
        if (source.Length < 1 || source[0] != expectedOpCode)
            return false;

        var validator = new PacketReader(source.Slice(1));
        int count = 0;
        while (validator.Remaining > 0)
        {
            if (!validator.TryReadUInt16(out var len) || len == 0 || !validator.TryReadBytes(len, out var slice))
                return false;
            if (requireNonZeroFirstByte && slice[0] == 0)
                return false;
            count++;
        }

        var reader = new PacketReader(source.Slice(1));
        while (reader.Remaining > 0)
        {
            var len = reader.ReadUInt16();
            onSubframe(reader.ReadBytes(len));
        }

        frameCount = count;
        return true;
    }

    /// <summary>Zero-allocation decoder overload when the caller does not need <c>frameCount</c>.</summary>
    /// <param name="source">Encoded multi-frame bytes.</param>
    /// <param name="onSubframe">Callback receiving each subframe span.</param>
    /// <param name="expectedOpCode">Expected leading batch opcode.</param>
    /// <param name="requireNonZeroFirstByte">When <c>true</c>, rejects subframes starting with <c>0x00</c>.</param>
    /// <returns><c>true</c> if the full batch was valid and dispatched; otherwise <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="onSubframe"/> is <c>null</c>.</exception>
    public static bool TryDecode(
        ReadOnlySpan<byte> source,
        ReadOnlySpanAction onSubframe,
        byte expectedOpCode = DefaultOpCode,
        bool requireNonZeroFirstByte = true) =>
        TryDecode(source, onSubframe, out _, expectedOpCode, requireNonZeroFirstByte);

    private static bool TryComputeEncodedLength(
        ReadOnlySpan<ReadOnlyMemory<byte>> subframes,
        bool requireNonZeroFirstByte,
        out int totalBytes,
        out string? error)
    {
        long total = 1;
        for (int i = 0; i < subframes.Length; i++)
        {
            var sf = subframes[i].Span;
            if (sf.Length == 0 || sf.Length > ushort.MaxValue || (requireNonZeroFirstByte && sf[0] == 0))
            {
                totalBytes = 0;
                error = requireNonZeroFirstByte
                    ? "Each subframe must be 1..65535 bytes and begin with a non-zero opcode."
                    : "Each subframe must be 1..65535 bytes.";
                return false;
            }
            total += 2L + sf.Length;
            if (total > int.MaxValue)
            {
                totalBytes = 0;
                error = "Total encoded multi-frame length exceeds Int32.MaxValue.";
                return false;
            }
        }
        totalBytes = (int)total;
        error = null;
        return true;
    }

    private static int WriteValidated(
        Span<byte> destination,
        ReadOnlySpan<ReadOnlyMemory<byte>> subframes,
        byte opCode)
    {
        var w = new PacketWriter(destination);
        w.WriteByte(opCode);
        for (int i = 0; i < subframes.Length; i++)
        {
            var sf = subframes[i].Span;
            w.WriteUInt16((ushort)sf.Length);
            w.WriteBytes(sf);
        }
        return w.Written;
    }
}
