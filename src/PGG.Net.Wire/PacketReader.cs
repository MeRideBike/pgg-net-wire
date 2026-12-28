using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Unicode;

namespace PGG.Net.Wire;

/// <summary>
/// Zero-allocation little-endian binary reader over a <see cref="ReadOnlySpan{T}"/>
/// (note: string-decoding methods allocate managed <see cref="string"/> instances).
/// Provides both throwing <c>Read*</c> helpers and non-throwing <c>TryRead*</c> methods
/// for untrusted network input decoding without exception-driven control flow.
/// Enforces canonical minimal LEB128 varints, strict <c>0</c>/<c>1</c> booleans, and valid UTF-8 strings.
/// Not thread-safe (stack-only <c>ref struct</c>).
/// </summary>
public ref struct PacketReader
{
    private ReadOnlySpan<byte> _buffer;
    private int _position;

    /// <summary>Initializes a reader starting at offset 0 of <paramref name="buffer"/>.</summary>
    /// <param name="buffer">Input frame buffer span.</param>
    public PacketReader(ReadOnlySpan<byte> buffer)
    {
        _buffer = buffer;
        _position = 0;
    }

    /// <summary>Total number of bytes consumed so far (alias for <see cref="Position"/>).</summary>
    public int Consumed => _position;

    /// <summary>Current read cursor offset in bytes.</summary>
    public int Position => _position;

    /// <summary>Number of unread bytes remaining in the buffer.</summary>
    public int Remaining => _buffer.Length - _position;

    /// <summary>Returns <c>true</c> if at least <paramref name="count"/> unread bytes remain (and <paramref name="count"/> is non-negative).</summary>
    /// <param name="count">Byte count to check.</param>
    /// <returns><c>true</c> when readable; otherwise <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool CanRead(int count) => count >= 0 && _buffer.Length - _position >= count;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Need(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (_buffer.Length - _position < count)
            throw new EndOfStreamException("PacketReader reached end of buffer.");
    }

    // ----- throwing Read* primitives -----

    /// <summary>Reads a single unsigned byte.</summary>
    /// <returns>Next byte.</returns>
    /// <exception cref="EndOfStreamException">Buffer is exhausted.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte ReadByte() { Need(1); return _buffer[_position++]; }

    /// <summary>Reads a single signed byte.</summary>
    /// <returns>Next signed byte.</returns>
    /// <exception cref="EndOfStreamException">Buffer is exhausted.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public sbyte ReadSByte() => unchecked((sbyte)ReadByte());

    /// <summary>Reads a strict boolean byte (<c>0</c> for <c>false</c>, <c>1</c> for <c>true</c>).</summary>
    /// <returns>Decoded boolean value.</returns>
    /// <exception cref="EndOfStreamException">Buffer is exhausted.</exception>
    /// <exception cref="FormatException">Byte value is neither <c>0</c> nor <c>1</c> (position rewound).</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool ReadBool()
    {
        int start = _position;
        byte b = ReadByte();
        if (b > 1)
        {
            _position = start;
            throw new FormatException("Boolean wire byte must be 0 or 1.");
        }
        return b == 1;
    }

    /// <summary>Reads a little-endian unsigned 16-bit integer.</summary>
    /// <returns>Decoded value.</returns>
    /// <exception cref="EndOfStreamException">Fewer than 2 bytes remain.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ushort ReadUInt16()
    {
        Need(2);
        var v = BinaryPrimitives.ReadUInt16LittleEndian(_buffer.Slice(_position));
        _position += 2;
        return v;
    }

    /// <summary>Reads a little-endian signed 16-bit integer.</summary>
    /// <returns>Decoded value.</returns>
    /// <exception cref="EndOfStreamException">Fewer than 2 bytes remain.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public short ReadInt16()
    {
        Need(2);
        var v = BinaryPrimitives.ReadInt16LittleEndian(_buffer.Slice(_position));
        _position += 2;
        return v;
    }

    /// <summary>Reads a little-endian unsigned 32-bit integer.</summary>
    /// <returns>Decoded value.</returns>
    /// <exception cref="EndOfStreamException">Fewer than 4 bytes remain.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public uint ReadUInt32()
    {
        Need(4);
        var v = BinaryPrimitives.ReadUInt32LittleEndian(_buffer.Slice(_position));
        _position += 4;
        return v;
    }

    /// <summary>Reads a little-endian signed 32-bit integer.</summary>
    /// <returns>Decoded value.</returns>
    /// <exception cref="EndOfStreamException">Fewer than 4 bytes remain.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int ReadInt32()
    {
        Need(4);
        var v = BinaryPrimitives.ReadInt32LittleEndian(_buffer.Slice(_position));
        _position += 4;
        return v;
    }

    /// <summary>Reads a little-endian unsigned 64-bit integer.</summary>
    /// <returns>Decoded value.</returns>
    /// <exception cref="EndOfStreamException">Fewer than 8 bytes remain.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ulong ReadUInt64()
    {
        Need(8);
        var v = BinaryPrimitives.ReadUInt64LittleEndian(_buffer.Slice(_position));
        _position += 8;
        return v;
    }

    /// <summary>Reads a little-endian signed 64-bit integer.</summary>
    /// <returns>Decoded value.</returns>
    /// <exception cref="EndOfStreamException">Fewer than 8 bytes remain.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long ReadInt64()
    {
        Need(8);
        var v = BinaryPrimitives.ReadInt64LittleEndian(_buffer.Slice(_position));
        _position += 8;
        return v;
    }

    /// <summary>Reads an IEEE 754 single-precision float in little-endian bit order.</summary>
    /// <returns>Decoded float value.</returns>
    /// <exception cref="EndOfStreamException">Fewer than 4 bytes remain.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float ReadSingle() => BitConverter.Int32BitsToSingle(unchecked((int)ReadUInt32()));

    /// <summary>Reads an IEEE 754 double-precision float in little-endian bit order.</summary>
    /// <returns>Decoded double value.</returns>
    /// <exception cref="EndOfStreamException">Fewer than 8 bytes remain.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double ReadDouble() => BitConverter.Int64BitsToDouble(unchecked((long)ReadUInt64()));

    /// <summary>Reads a canonical unsigned 32-bit LEB128 varint (rewinding on failure).</summary>
    /// <returns>Decoded unsigned 32-bit integer.</returns>
    /// <exception cref="FormatException">Encoding is truncated, overflows 32 bits, or is non-canonical.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public uint ReadVarUInt32()
    {
        int start = _position;
        if (!TryReadVarUInt32(out var v))
        {
            _position = start;
            throw new FormatException("Invalid, non-canonical, or truncated 32-bit VarUInt LEB128 encoding.");
        }
        return v;
    }

    /// <summary>Reads a ZigZag-encoded signed 32-bit canonical LEB128 varint (rewinding on failure).</summary>
    /// <returns>Decoded signed 32-bit integer.</returns>
    /// <exception cref="FormatException">Encoding is truncated, overflows 32 bits, or is non-canonical.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int ReadVarInt32() => ZigZag.Decode32(ReadVarUInt32());

    /// <summary>Reads a canonical unsigned 64-bit LEB128 varint (rewinding on failure).</summary>
    /// <returns>Decoded unsigned 64-bit integer.</returns>
    /// <exception cref="FormatException">Encoding is truncated, overflows 64 bits, or is non-canonical.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ulong ReadVarUInt64()
    {
        int start = _position;
        if (!TryReadVarUInt64(out var v))
        {
            _position = start;
            throw new FormatException("Invalid, non-canonical, or truncated 64-bit VarUInt LEB128 encoding.");
        }
        return v;
    }

    /// <summary>Reads a ZigZag-encoded signed 64-bit canonical LEB128 varint (rewinding on failure).</summary>
    /// <returns>Decoded signed 64-bit integer.</returns>
    /// <exception cref="FormatException">Encoding is truncated, overflows 64 bits, or is non-canonical.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long ReadVarInt64() => ZigZag.Decode64(ReadVarUInt64());

    /// <summary>Slices the next <paramref name="length"/> bytes without copying.</summary>
    /// <param name="length">Number of bytes to read (must be non-negative).</param>
    /// <returns>Zero-copy span view over the underlying buffer.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is negative.</exception>
    /// <exception cref="EndOfStreamException">Fewer than <paramref name="length"/> bytes remain.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlySpan<byte> ReadBytes(int length)
    {
        Need(length);
        var slice = _buffer.Slice(_position, length);
        _position += length;
        return slice;
    }

    /// <summary>Reads an 8-bit length-prefixed byte slice (rewinding on failure).</summary>
    /// <returns>Zero-copy span view over the payload bytes.</returns>
    /// <exception cref="EndOfStreamException">Buffer is truncated.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlySpan<byte> ReadBytes8()
    {
        int start = _position;
        try { return ReadBytes(ReadByte()); }
        catch { _position = start; throw; }
    }

    /// <summary>Reads a 16-bit length-prefixed byte slice (rewinding on failure).</summary>
    /// <returns>Zero-copy span view over the payload bytes.</returns>
    /// <exception cref="EndOfStreamException">Buffer is truncated.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlySpan<byte> ReadBytes16()
    {
        int start = _position;
        try { return ReadBytes(ReadUInt16()); }
        catch { _position = start; throw; }
    }

    /// <summary>Reads a 32-bit length-prefixed byte slice (rewinding on failure).</summary>
    /// <returns>Zero-copy span view over the payload bytes.</returns>
    /// <exception cref="FormatException">Declared length exceeds <see cref="int.MaxValue"/>.</exception>
    /// <exception cref="EndOfStreamException">Buffer is truncated.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlySpan<byte> ReadBytes32()
    {
        int start = _position;
        try
        {
            uint len = ReadUInt32();
            if (len > int.MaxValue)
                throw new FormatException("Byte slice length exceeds Int32.MaxValue.");
            return ReadBytes((int)len);
        }
        catch { _position = start; throw; }
    }

    /// <summary>Reads a 16-bit length-prefixed strictly validated UTF-8 string (rewinding on failure).</summary>
    /// <returns>Decoded string (allocates when non-empty).</returns>
    /// <exception cref="EndOfStreamException">Buffer is truncated.</exception>
    /// <exception cref="FormatException">Payload bytes are not valid UTF-8.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string ReadString16()
    {
        int start = _position;
        try
        {
            ushort len = ReadUInt16();
            if (len == 0) return string.Empty;
            var bytes = ReadBytes(len);
            if (!Utf8.IsValid(bytes))
                throw new FormatException("String16 payload contains invalid UTF-8 bytes.");
            return Encoding.UTF8.GetString(bytes);
        }
        catch { _position = start; throw; }
    }

    /// <summary>Reads a 16-bit length-prefixed strictly validated UTF-8 string where <c>0xFFFF</c> decodes to <c>null</c> (rewinding on failure).</summary>
    /// <returns>Decoded string or <c>null</c> when length sentinel is <c>0xFFFF</c>.</returns>
    /// <exception cref="EndOfStreamException">Buffer is truncated.</exception>
    /// <exception cref="FormatException">Payload bytes are not valid UTF-8.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string? ReadString16OrNull()
    {
        int start = _position;
        try
        {
            ushort len = ReadUInt16();
            if (len == 0xFFFF) return null;
            if (len == 0) return string.Empty;
            var bytes = ReadBytes(len);
            if (!Utf8.IsValid(bytes))
                throw new FormatException("String16OrNull payload contains invalid UTF-8 bytes.");
            return Encoding.UTF8.GetString(bytes);
        }
        catch { _position = start; throw; }
    }

    /// <summary>Advances the read cursor by <paramref name="count"/> bytes.</summary>
    /// <param name="count">Number of bytes to skip (must be non-negative).</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
    /// <exception cref="EndOfStreamException">Fewer than <paramref name="count"/> bytes remain.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Skip(int count) { Need(count); _position += count; }

    /// <summary>Returns the next byte without advancing <see cref="Position"/>.</summary>
    /// <returns>Next unread byte.</returns>
    /// <exception cref="EndOfStreamException">Buffer is exhausted.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte PeekByte() { Need(1); return _buffer[_position]; }

    // ----- non-throwing TryRead* primitives -----

    /// <summary>Attempts to read a single unsigned byte without throwing.</summary>
    /// <param name="value">Decoded byte when returning <c>true</c>.</param>
    /// <returns><c>true</c> if available; otherwise <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadByte(out byte value)
    {
        if (!CanRead(1)) { value = 0; return false; }
        value = _buffer[_position++];
        return true;
    }

    /// <summary>Attempts to read a single signed byte without throwing.</summary>
    /// <param name="value">Decoded signed byte when returning <c>true</c>.</param>
    /// <returns><c>true</c> if available; otherwise <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadSByte(out sbyte value)
    {
        if (!TryReadByte(out var b)) { value = 0; return false; }
        value = unchecked((sbyte)b);
        return true;
    }

    /// <summary>Attempts to read a strict boolean byte (<c>0</c> or <c>1</c>) without throwing (rewinding on invalid byte).</summary>
    /// <param name="value">Decoded boolean when returning <c>true</c>.</param>
    /// <returns><c>true</c> if a valid <c>0</c>/<c>1</c> byte was read; otherwise <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadBool(out bool value)
    {
        int start = _position;
        if (!TryReadByte(out var b)) { value = false; return false; }
        if (b > 1) { _position = start; value = false; return false; }
        value = b == 1;
        return true;
    }

    /// <summary>Attempts to read a little-endian unsigned 16-bit integer without throwing.</summary>
    /// <param name="value">Decoded value when returning <c>true</c>.</param>
    /// <returns><c>true</c> if 2 bytes were available; otherwise <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadUInt16(out ushort value)
    {
        if (!CanRead(2)) { value = 0; return false; }
        value = BinaryPrimitives.ReadUInt16LittleEndian(_buffer.Slice(_position));
        _position += 2;
        return true;
    }

    /// <summary>Attempts to read a little-endian signed 16-bit integer without throwing.</summary>
    /// <param name="value">Decoded value when returning <c>true</c>.</param>
    /// <returns><c>true</c> if 2 bytes were available; otherwise <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadInt16(out short value)
    {
        if (!CanRead(2)) { value = 0; return false; }
        value = BinaryPrimitives.ReadInt16LittleEndian(_buffer.Slice(_position));
        _position += 2;
        return true;
    }

    /// <summary>Attempts to read a little-endian unsigned 32-bit integer without throwing.</summary>
    /// <param name="value">Decoded value when returning <c>true</c>.</param>
    /// <returns><c>true</c> if 4 bytes were available; otherwise <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadUInt32(out uint value)
    {
        if (!CanRead(4)) { value = 0; return false; }
        value = BinaryPrimitives.ReadUInt32LittleEndian(_buffer.Slice(_position));
        _position += 4;
        return true;
    }

    /// <summary>Attempts to read a little-endian signed 32-bit integer without throwing.</summary>
    /// <param name="value">Decoded value when returning <c>true</c>.</param>
    /// <returns><c>true</c> if 4 bytes were available; otherwise <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadInt32(out int value)
    {
        if (!CanRead(4)) { value = 0; return false; }
        value = BinaryPrimitives.ReadInt32LittleEndian(_buffer.Slice(_position));
        _position += 4;
        return true;
    }

    /// <summary>Attempts to read a little-endian unsigned 64-bit integer without throwing.</summary>
    /// <param name="value">Decoded value when returning <c>true</c>.</param>
    /// <returns><c>true</c> if 8 bytes were available; otherwise <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadUInt64(out ulong value)
    {
        if (!CanRead(8)) { value = 0; return false; }
        value = BinaryPrimitives.ReadUInt64LittleEndian(_buffer.Slice(_position));
        _position += 8;
        return true;
    }

    /// <summary>Attempts to read a little-endian signed 64-bit integer without throwing.</summary>
    /// <param name="value">Decoded value when returning <c>true</c>.</param>
    /// <returns><c>true</c> if 8 bytes were available; otherwise <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadInt64(out long value)
    {
        if (!CanRead(8)) { value = 0; return false; }
        value = BinaryPrimitives.ReadInt64LittleEndian(_buffer.Slice(_position));
        _position += 8;
        return true;
    }

    /// <summary>Attempts to read an IEEE 754 single-precision float without throwing.</summary>
    /// <param name="value">Decoded value when returning <c>true</c>.</param>
    /// <returns><c>true</c> if 4 bytes were available; otherwise <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadSingle(out float value)
    {
        if (!TryReadUInt32(out var bits)) { value = 0; return false; }
        value = BitConverter.Int32BitsToSingle(unchecked((int)bits));
        return true;
    }

    /// <summary>Attempts to read an IEEE 754 double-precision float without throwing.</summary>
    /// <param name="value">Decoded value when returning <c>true</c>.</param>
    /// <returns><c>true</c> if 8 bytes were available; otherwise <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadDouble(out double value)
    {
        if (!TryReadUInt64(out var bits)) { value = 0; return false; }
        value = BitConverter.Int64BitsToDouble(unchecked((long)bits));
        return true;
    }

    /// <summary>
    /// Attempts to read a canonical unsigned 32-bit LEB128 varint without throwing.
    /// Rejects truncated sequences, overflows past 32 bits, and non-canonical overlong encodings; rewinds on failure.
    /// </summary>
    /// <param name="value">Decoded value when returning <c>true</c>.</param>
    /// <returns><c>true</c> if valid; otherwise <c>false</c>.</returns>
    public bool TryReadVarUInt32(out uint value)
    {
        int start = _position;
        uint v = 0;
        int shift = 0;
        while (true)
        {
            if (!CanRead(1)) { _position = start; value = 0; return false; }
            byte b = _buffer[_position++];
            if (shift == 28 && (b & 0xF0u) != 0) { _position = start; value = 0; return false; }
            v |= (uint)(b & 0x7Fu) << shift;
            if ((b & 0x80u) == 0)
            {
                if (b == 0 && shift > 0) { _position = start; value = 0; return false; }
                value = v;
                return true;
            }
            shift += 7;
        }
    }

    /// <summary>Attempts to read a ZigZag-encoded signed 32-bit canonical LEB128 varint without throwing.</summary>
    /// <param name="value">Decoded value when returning <c>true</c>.</param>
    /// <returns><c>true</c> if valid; otherwise <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadVarInt32(out int value)
    {
        if (!TryReadVarUInt32(out var raw)) { value = 0; return false; }
        value = ZigZag.Decode32(raw);
        return true;
    }

    /// <summary>
    /// Attempts to read a canonical unsigned 64-bit LEB128 varint without throwing.
    /// Rejects truncated sequences, overflows past 64 bits, and non-canonical overlong encodings; rewinds on failure.
    /// </summary>
    /// <param name="value">Decoded value when returning <c>true</c>.</param>
    /// <returns><c>true</c> if valid; otherwise <c>false</c>.</returns>
    public bool TryReadVarUInt64(out ulong value)
    {
        int start = _position;
        ulong v = 0;
        int shift = 0;
        while (true)
        {
            if (!CanRead(1)) { _position = start; value = 0; return false; }
            byte b = _buffer[_position++];
            if (shift == 63 && (b & 0xFEu) != 0) { _position = start; value = 0; return false; }
            v |= (ulong)(b & 0x7Ful) << shift;
            if ((b & 0x80u) == 0)
            {
                if (b == 0 && shift > 0) { _position = start; value = 0; return false; }
                value = v;
                return true;
            }
            shift += 7;
        }
    }

    /// <summary>Attempts to read a ZigZag-encoded signed 64-bit canonical LEB128 varint without throwing.</summary>
    /// <param name="value">Decoded value when returning <c>true</c>.</param>
    /// <returns><c>true</c> if valid; otherwise <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadVarInt64(out long value)
    {
        if (!TryReadVarUInt64(out var raw)) { value = 0; return false; }
        value = ZigZag.Decode64(raw);
        return true;
    }

    /// <summary>Attempts to slice <paramref name="length"/> bytes without copying or throwing.</summary>
    /// <param name="length">Number of bytes to slice.</param>
    /// <param name="slice">Sliced bytes when returning <c>true</c>.</param>
    /// <returns><c>true</c> if <paramref name="length"/> is non-negative and available; otherwise <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadBytes(int length, out ReadOnlySpan<byte> slice)
    {
        if (!CanRead(length)) { slice = default; return false; }
        slice = _buffer.Slice(_position, length);
        _position += length;
        return true;
    }

    /// <summary>Attempts to read an 8-bit length-prefixed byte slice without throwing (rewinding on failure).</summary>
    /// <param name="slice">Sliced bytes when returning <c>true</c>.</param>
    /// <returns><c>true</c> if valid and complete; otherwise <c>false</c>.</returns>
    public bool TryReadBytes8(out ReadOnlySpan<byte> slice)
    {
        int start = _position;
        if (!TryReadByte(out var len) || !TryReadBytes(len, out slice))
        {
            _position = start;
            slice = default;
            return false;
        }
        return true;
    }

    /// <summary>Attempts to read a 16-bit length-prefixed byte slice without throwing (rewinding on failure).</summary>
    /// <param name="slice">Sliced bytes when returning <c>true</c>.</param>
    /// <returns><c>true</c> if valid and complete; otherwise <c>false</c>.</returns>
    public bool TryReadBytes16(out ReadOnlySpan<byte> slice)
    {
        int start = _position;
        if (!TryReadUInt16(out var len) || !TryReadBytes(len, out slice))
        {
            _position = start;
            slice = default;
            return false;
        }
        return true;
    }

    /// <summary>Attempts to read a 32-bit length-prefixed byte slice without throwing (rewinding on failure).</summary>
    /// <param name="slice">Sliced bytes when returning <c>true</c>.</param>
    /// <returns><c>true</c> if length fits in <see cref="int"/> and bytes are complete; otherwise <c>false</c>.</returns>
    public bool TryReadBytes32(out ReadOnlySpan<byte> slice)
    {
        int start = _position;
        if (!TryReadUInt32(out var len) || len > int.MaxValue || !TryReadBytes((int)len, out slice))
        {
            _position = start;
            slice = default;
            return false;
        }
        return true;
    }

    /// <summary>Attempts to read a 16-bit length-prefixed strictly validated UTF-8 string without throwing (rewinding on failure).</summary>
    /// <param name="value">Decoded string when returning <c>true</c> (allocates when non-empty).</param>
    /// <returns><c>true</c> if bytes are complete and valid UTF-8; otherwise <c>false</c>.</returns>
    public bool TryReadString16(out string value)
    {
        int start = _position;
        if (!TryReadUInt16(out var len)) { value = string.Empty; return false; }
        if (len == 0) { value = string.Empty; return true; }
        if (!TryReadBytes(len, out var bytes) || !Utf8.IsValid(bytes))
        {
            _position = start;
            value = string.Empty;
            return false;
        }
        value = Encoding.UTF8.GetString(bytes);
        return true;
    }

    /// <summary>Attempts to read a 16-bit length-prefixed strictly validated UTF-8 string where <c>0xFFFF</c> decodes to <c>null</c> without throwing (rewinding on failure).</summary>
    /// <param name="value">Decoded string or <c>null</c> when returning <c>true</c>.</param>
    /// <returns><c>true</c> if sentinel or valid complete UTF-8 bytes were read; otherwise <c>false</c>.</returns>
    public bool TryReadString16OrNull(out string? value)
    {
        int start = _position;
        if (!TryReadUInt16(out var len)) { value = null; return false; }
        if (len == 0xFFFF) { value = null; return true; }
        if (len == 0) { value = string.Empty; return true; }
        if (!TryReadBytes(len, out var bytes) || !Utf8.IsValid(bytes))
        {
            _position = start;
            value = null;
            return false;
        }
        value = Encoding.UTF8.GetString(bytes);
        return true;
    }

    /// <summary>Attempts to advance the read cursor by <paramref name="count"/> bytes without throwing.</summary>
    /// <param name="count">Non-negative byte count to skip.</param>
    /// <returns><c>true</c> if skipped; otherwise <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TrySkip(int count)
    {
        if (!CanRead(count)) return false;
        _position += count;
        return true;
    }

    /// <summary>Attempts to read the next byte without advancing <see cref="Position"/> or throwing.</summary>
    /// <param name="value">Next unread byte when returning <c>true</c>.</param>
    /// <returns><c>true</c> if available; otherwise <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryPeekByte(out byte value)
    {
        if (!CanRead(1)) { value = 0; return false; }
        value = _buffer[_position];
        return true;
    }
}
