namespace PGG.Net.Wire;

/// <summary>
/// Batch frame packer and zero-allocation span decoder.
/// Wire format: <c>[u8 opCode][ [u16 length][subframe bytes] ... ]</c>.
/// </summary>
public static class MultiFrame
{
    public const byte DefaultOpCode = 0x7F;

    public delegate void ReadOnlySpanAction(ReadOnlySpan<byte> subframe);

    public static int Encode(
        Span<byte> destination,
        ReadOnlyMemory<byte>[] subframes,
        byte opCode = DefaultOpCode,
        bool requireNonZeroFirstByte = true)
    {
        ArgumentNullException.ThrowIfNull(subframes);
        return Encode(destination, subframes.AsSpan(), opCode, requireNonZeroFirstByte);
    }

    public static int Encode(
        Span<byte> destination,
        ReadOnlySpan<ReadOnlyMemory<byte>> subframes,
        byte opCode = DefaultOpCode,
        bool requireNonZeroFirstByte = true)
    {
        // Validate total length and subframe invariants before mutating destination.
        int totalBytes = 1;
        for (int i = 0; i < subframes.Length; i++)
        {
            var sf = subframes[i].Span;
            if (sf.Length == 0 || (requireNonZeroFirstByte && sf[0] == 0))
                throw new ArgumentException(
                    requireNonZeroFirstByte
                        ? "Subframe must be non-empty and begin with a non-zero opcode."
                        : "Subframe must be non-empty.",
                    nameof(subframes));
            if (sf.Length > ushort.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(subframes), "Subframe exceeds 65535 bytes.");

            totalBytes = checked(totalBytes + 2 + sf.Length);
        }
        if (totalBytes > destination.Length)
            throw new IndexOutOfRangeException("Destination buffer capacity exceeded.");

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

    /// <summary>
    /// Decodes a batched frame and invokes <paramref name="onSubframe"/> with copied <see cref="ReadOnlyMemory{T}"/> slices.
    /// Throws <see cref="ArgumentException"/> on malformed input.
    /// </summary>
    public static int Decode(
        ReadOnlySpan<byte> source,
        Action<ReadOnlyMemory<byte>> onSubframe,
        byte expectedOpCode = DefaultOpCode,
        bool requireNonZeroFirstByte = true)
    {
        ArgumentNullException.ThrowIfNull(onSubframe);
        if (source.Length < 1) throw new ArgumentException("Frame is empty.", nameof(source));
        if (source[0] != expectedOpCode) throw new ArgumentException($"Expected opcode 0x{expectedOpCode:X2}.", nameof(source));

        // Validate structure fully before invoking callbacks (consistent with TryDecode).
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
    /// from <paramref name="source"/>. Returns <c>false</c> on malformed frames without throwing.
    /// </summary>
    public static bool TryDecode(
        ReadOnlySpan<byte> source,
        ReadOnlySpanAction onSubframe,
        out int frameCount,
        byte expectedOpCode = DefaultOpCode,
        bool requireNonZeroFirstByte = true)
    {
        frameCount = 0;
        if (onSubframe is null || source.Length < 1 || source[0] != expectedOpCode)
            return false;

        // Validate structure completely before invoking caller callbacks (prevents partial side effects).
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

    public static bool TryDecode(
        ReadOnlySpan<byte> source,
        ReadOnlySpanAction onSubframe,
        byte expectedOpCode = DefaultOpCode,
        bool requireNonZeroFirstByte = true) =>
        TryDecode(source, onSubframe, out _, expectedOpCode, requireNonZeroFirstByte);
}
