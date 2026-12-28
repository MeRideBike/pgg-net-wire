using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Text;

namespace PGG.Net.Wire;

/// <summary>
/// Zero-allocation little-endian binary reader over a <see cref="ReadOnlySpan{T}"/>.
/// Provides both throwing <c>Read*</c> helpers and non-throwing <c>TryRead*</c> methods
/// for untrusted network input decoding without exception-driven control flow.
/// </summary>
public ref struct PacketReader
{
    private ReadOnlySpan<byte> _buffer;
    private int _position;

    public PacketReader(ReadOnlySpan<byte> buffer)
    {
        _buffer = buffer;
        _position = 0;
    }

    public int Consumed => _position;
    public int Position => _position;
    public int Remaining => _buffer.Length - _position;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool CanRead(int count) => count >= 0 && _buffer.Length - _position >= count;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Need(int count)
    {
        if (!CanRead(count))
            throw new IndexOutOfRangeException("PacketReader reached end of buffer.");
    }

    // ----- throwing Read* primitives -----

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte ReadByte() { Need(1); return _buffer[_position++]; }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public sbyte ReadSByte() => unchecked((sbyte)ReadByte());

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool ReadBool() => ReadByte() != 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ushort ReadUInt16()
    {
        Need(2);
        var v = BinaryPrimitives.ReadUInt16LittleEndian(_buffer.Slice(_position));
        _position += 2;
        return v;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public short ReadInt16()
    {
        Need(2);
        var v = BinaryPrimitives.ReadInt16LittleEndian(_buffer.Slice(_position));
        _position += 2;
        return v;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public uint ReadUInt32()
    {
        Need(4);
        var v = BinaryPrimitives.ReadUInt32LittleEndian(_buffer.Slice(_position));
        _position += 4;
        return v;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int ReadInt32()
    {
        Need(4);
        var v = BinaryPrimitives.ReadInt32LittleEndian(_buffer.Slice(_position));
        _position += 4;
        return v;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ulong ReadUInt64()
    {
        Need(8);
        var v = BinaryPrimitives.ReadUInt64LittleEndian(_buffer.Slice(_position));
        _position += 8;
        return v;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long ReadInt64()
    {
        Need(8);
        var v = BinaryPrimitives.ReadInt64LittleEndian(_buffer.Slice(_position));
        _position += 8;
        return v;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float ReadSingle() => BitConverter.Int32BitsToSingle(unchecked((int)ReadUInt32()));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double ReadDouble() => BitConverter.Int64BitsToDouble(unchecked((long)ReadUInt64()));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public uint ReadVarUInt32()
    {
        int start = _position;
        if (!TryReadVarUInt32(out var v))
        {
            _position = start;
            throw new FormatException("Invalid or truncated 32-bit VarUInt LEB128 encoding.");
        }
        return v;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int ReadVarInt32() => ZigZag.Decode32(ReadVarUInt32());

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ulong ReadVarUInt64()
    {
        int start = _position;
        if (!TryReadVarUInt64(out var v))
        {
            _position = start;
            throw new FormatException("Invalid or truncated 64-bit VarUInt LEB128 encoding.");
        }
        return v;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long ReadVarInt64() => ZigZag.Decode64(ReadVarUInt64());

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlySpan<byte> ReadBytes(int length)
    {
        Need(length);
        var slice = _buffer.Slice(_position, length);
        _position += length;
        return slice;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlySpan<byte> ReadBytes8()
    {
        int start = _position;
        try { return ReadBytes(ReadByte()); }
        catch { _position = start; throw; }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlySpan<byte> ReadBytes16()
    {
        int start = _position;
        try { return ReadBytes(ReadUInt16()); }
        catch { _position = start; throw; }
    }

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

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string ReadString16()
    {
        int start = _position;
        try
        {
            ushort len = ReadUInt16();
            if (len == 0) return string.Empty;
            return Encoding.UTF8.GetString(ReadBytes(len));
        }
        catch { _position = start; throw; }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public string? ReadString16OrNull()
    {
        int start = _position;
        try
        {
            ushort len = ReadUInt16();
            if (len == 0xFFFF) return null;
            if (len == 0) return string.Empty;
            return Encoding.UTF8.GetString(ReadBytes(len));
        }
        catch { _position = start; throw; }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Skip(int count) { Need(count); _position += count; }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte PeekByte() { Need(1); return _buffer[_position]; }

    // ----- non-throwing TryRead* primitives -----

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadByte(out byte value)
    {
        if (!CanRead(1)) { value = 0; return false; }
        value = _buffer[_position++];
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadSByte(out sbyte value)
    {
        if (!TryReadByte(out var b)) { value = 0; return false; }
        value = unchecked((sbyte)b);
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadBool(out bool value)
    {
        if (!TryReadByte(out var b)) { value = false; return false; }
        value = b != 0;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadUInt16(out ushort value)
    {
        if (!CanRead(2)) { value = 0; return false; }
        value = BinaryPrimitives.ReadUInt16LittleEndian(_buffer.Slice(_position));
        _position += 2;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadInt16(out short value)
    {
        if (!CanRead(2)) { value = 0; return false; }
        value = BinaryPrimitives.ReadInt16LittleEndian(_buffer.Slice(_position));
        _position += 2;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadUInt32(out uint value)
    {
        if (!CanRead(4)) { value = 0; return false; }
        value = BinaryPrimitives.ReadUInt32LittleEndian(_buffer.Slice(_position));
        _position += 4;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadInt32(out int value)
    {
        if (!CanRead(4)) { value = 0; return false; }
        value = BinaryPrimitives.ReadInt32LittleEndian(_buffer.Slice(_position));
        _position += 4;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadUInt64(out ulong value)
    {
        if (!CanRead(8)) { value = 0; return false; }
        value = BinaryPrimitives.ReadUInt64LittleEndian(_buffer.Slice(_position));
        _position += 8;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadInt64(out long value)
    {
        if (!CanRead(8)) { value = 0; return false; }
        value = BinaryPrimitives.ReadInt64LittleEndian(_buffer.Slice(_position));
        _position += 8;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadSingle(out float value)
    {
        if (!TryReadUInt32(out var bits)) { value = 0; return false; }
        value = BitConverter.Int32BitsToSingle(unchecked((int)bits));
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadDouble(out double value)
    {
        if (!TryReadUInt64(out var bits)) { value = 0; return false; }
        value = BitConverter.Int64BitsToDouble(unchecked((long)bits));
        return true;
    }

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
            if ((b & 0x80u) == 0) { value = v; return true; }
            shift += 7;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadVarInt32(out int value)
    {
        if (!TryReadVarUInt32(out var raw)) { value = 0; return false; }
        value = ZigZag.Decode32(raw);
        return true;
    }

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
            if ((b & 0x80u) == 0) { value = v; return true; }
            shift += 7;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadVarInt64(out long value)
    {
        if (!TryReadVarUInt64(out var raw)) { value = 0; return false; }
        value = ZigZag.Decode64(raw);
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryReadBytes(int length, out ReadOnlySpan<byte> slice)
    {
        if (!CanRead(length)) { slice = default; return false; }
        slice = _buffer.Slice(_position, length);
        _position += length;
        return true;
    }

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

    public bool TryReadString16(out string value)
    {
        int start = _position;
        if (!TryReadUInt16(out var len)) { value = string.Empty; return false; }
        if (len == 0) { value = string.Empty; return true; }
        if (!TryReadBytes(len, out var bytes)) { _position = start; value = string.Empty; return false; }
        value = Encoding.UTF8.GetString(bytes);
        return true;
    }

    public bool TryReadString16OrNull(out string? value)
    {
        int start = _position;
        if (!TryReadUInt16(out var len)) { value = null; return false; }
        if (len == 0xFFFF) { value = null; return true; }
        if (len == 0) { value = string.Empty; return true; }
        if (!TryReadBytes(len, out var bytes)) { _position = start; value = null; return false; }
        value = Encoding.UTF8.GetString(bytes);
        return true;
    }
}
