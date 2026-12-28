using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Text;

namespace PGG.Net.Wire;

/// <summary>
/// Zero-allocation little-endian binary writer over a caller-supplied <see cref="Span{T}"/>.
/// Supports fixed scalars, canonical LEB128 varints, ZigZag signed varints, length-prefixed slices/strings,
/// alignment padding, and 16-bit framed length backfill.
/// All capacity checks execute before mutating <see cref="Position"/> or writing length prefixes.
/// Not thread-safe (stack-only <c>ref struct</c>).
/// </summary>
public ref struct PacketWriter
{
    private Span<byte> _buffer;
    private int _position;

    /// <summary>Initializes a writer starting at offset 0 of <paramref name="buffer"/>.</summary>
    /// <param name="buffer">Destination buffer span.</param>
    public PacketWriter(Span<byte> buffer)
    {
        _buffer = buffer;
        _position = 0;
    }

    /// <summary>Total number of bytes written so far (alias for <see cref="Position"/>).</summary>
    public int Written => _position;

    /// <summary>Current write cursor offset in bytes.</summary>
    public int Position => _position;

    /// <summary>Remaining writable capacity in bytes.</summary>
    public int Remaining => _buffer.Length - _position;

    /// <summary>Read-only view over the bytes written so far (<c>[0..Position]</c>).</summary>
    public ReadOnlySpan<byte> WrittenSpan => _buffer.Slice(0, _position);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Ensure(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count > _buffer.Length - _position)
            throw new InvalidOperationException("PacketWriter buffer capacity exceeded.");
    }

    // ----- fixed scalars -----

    /// <summary>Writes a single unsigned byte.</summary>
    /// <param name="value">Byte value to write.</param>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteByte(byte value)
    {
        Ensure(1);
        _buffer[_position++] = value;
    }

    /// <summary>Writes a single signed byte.</summary>
    /// <param name="value">Signed byte value to write.</param>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteSByte(sbyte value) => WriteByte(unchecked((byte)value));

    /// <summary>Writes a boolean encoded as <c>0</c> (<c>false</c>) or <c>1</c> (<c>true</c>).</summary>
    /// <param name="value">Boolean value to write.</param>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteBool(bool value) => WriteByte(value ? (byte)1 : (byte)0);

    /// <summary>Writes a little-endian unsigned 16-bit integer.</summary>
    /// <param name="value">Value to write.</param>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteUInt16(ushort value)
    {
        Ensure(2);
        BinaryPrimitives.WriteUInt16LittleEndian(_buffer.Slice(_position), value);
        _position += 2;
    }

    /// <summary>Writes a little-endian signed 16-bit integer.</summary>
    /// <param name="value">Value to write.</param>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteInt16(short value)
    {
        Ensure(2);
        BinaryPrimitives.WriteInt16LittleEndian(_buffer.Slice(_position), value);
        _position += 2;
    }

    /// <summary>Writes a little-endian unsigned 32-bit integer.</summary>
    /// <param name="value">Value to write.</param>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteUInt32(uint value)
    {
        Ensure(4);
        BinaryPrimitives.WriteUInt32LittleEndian(_buffer.Slice(_position), value);
        _position += 4;
    }

    /// <summary>Writes a little-endian signed 32-bit integer.</summary>
    /// <param name="value">Value to write.</param>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteInt32(int value)
    {
        Ensure(4);
        BinaryPrimitives.WriteInt32LittleEndian(_buffer.Slice(_position), value);
        _position += 4;
    }

    /// <summary>Writes a little-endian unsigned 64-bit integer.</summary>
    /// <param name="value">Value to write.</param>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteUInt64(ulong value)
    {
        Ensure(8);
        BinaryPrimitives.WriteUInt64LittleEndian(_buffer.Slice(_position), value);
        _position += 8;
    }

    /// <summary>Writes a little-endian signed 64-bit integer.</summary>
    /// <param name="value">Value to write.</param>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteInt64(long value)
    {
        Ensure(8);
        BinaryPrimitives.WriteInt64LittleEndian(_buffer.Slice(_position), value);
        _position += 8;
    }

    /// <summary>Writes an IEEE 754 single-precision float in little-endian bit order.</summary>
    /// <param name="value">Float value to write.</param>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteSingle(float value) => WriteUInt32(unchecked((uint)BitConverter.SingleToInt32Bits(value)));

    /// <summary>Writes an IEEE 754 double-precision float in little-endian bit order.</summary>
    /// <param name="value">Double value to write.</param>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteDouble(double value) => WriteUInt64(unchecked((ulong)BitConverter.DoubleToInt64Bits(value)));

    // ----- varints (canonical LEB128 + ZigZag) -----

    /// <summary>Writes an unsigned 32-bit integer using canonical minimal LEB128 encoding (1–5 bytes).</summary>
    /// <param name="value">Value to write.</param>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteVarUInt32(uint value)
    {
        int len = VarUInt32Size(value);
        Ensure(len);
        while (value >= 0x80u)
        {
            _buffer[_position++] = (byte)((value & 0x7Fu) | 0x80u);
            value >>= 7;
        }
        _buffer[_position++] = (byte)value;
    }

    /// <summary>Writes a signed 32-bit integer using ZigZag + canonical LEB128 encoding (1–5 bytes).</summary>
    /// <param name="value">Value to write.</param>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteVarInt32(int value) => WriteVarUInt32(ZigZag.Encode32(value));

    /// <summary>Writes an unsigned 64-bit integer using canonical minimal LEB128 encoding (1–10 bytes).</summary>
    /// <param name="value">Value to write.</param>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteVarUInt64(ulong value)
    {
        int len = VarUInt64Size(value);
        Ensure(len);
        while (value >= 0x80ul)
        {
            _buffer[_position++] = (byte)((value & 0x7Ful) | 0x80ul);
            value >>= 7;
        }
        _buffer[_position++] = (byte)value;
    }

    /// <summary>Writes a signed 64-bit integer using ZigZag + canonical LEB128 encoding (1–10 bytes).</summary>
    /// <param name="value">Value to write.</param>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteVarInt64(long value) => WriteVarUInt64(ZigZag.Encode64(value));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int VarUInt32Size(uint value)
    {
        int size = 1;
        while (value >= 0x80u) { value >>= 7; size++; }
        return size;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int VarUInt64Size(ulong value)
    {
        int size = 1;
        while (value >= 0x80ul) { value >>= 7; size++; }
        return size;
    }

    // ----- raw & length-prefixed bytes -----

    /// <summary>Copies raw bytes into the output buffer without a length prefix.</summary>
    /// <param name="data">Source bytes to copy.</param>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteBytes(ReadOnlySpan<byte> data)
    {
        Ensure(data.Length);
        data.CopyTo(_buffer.Slice(_position));
        _position += data.Length;
    }

    /// <summary>Writes bytes prefixed by an 8-bit unsigned length (<c>0..255</c>).</summary>
    /// <param name="data">Source bytes to write.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="data"/> exceeds 255 bytes.</exception>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteBytes8(ReadOnlySpan<byte> data)
    {
        if (data.Length > byte.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(data), "Length exceeds 255 bytes.");
        Ensure(1 + data.Length);
        WriteByte((byte)data.Length);
        WriteBytes(data);
    }

    /// <summary>Writes bytes prefixed by a little-endian 16-bit unsigned length (<c>0..65535</c>).</summary>
    /// <param name="data">Source bytes to write.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="data"/> exceeds 65535 bytes.</exception>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteBytes16(ReadOnlySpan<byte> data)
    {
        if ((uint)data.Length > ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(data), "Length exceeds 65535 bytes.");
        Ensure(2 + data.Length);
        WriteUInt16((ushort)data.Length);
        WriteBytes(data);
    }

    /// <summary>Writes bytes prefixed by a little-endian 32-bit unsigned length.</summary>
    /// <param name="data">Source bytes to write.</param>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteBytes32(ReadOnlySpan<byte> data)
    {
        int remaining = _buffer.Length - _position;
        if (remaining < 4 || data.Length > remaining - 4)
            throw new InvalidOperationException("PacketWriter buffer capacity exceeded.");
        WriteUInt32((uint)data.Length);
        WriteBytes(data);
    }

    // ----- UTF-8 strings -----

    /// <summary>
    /// Writes a UTF-8 string prefixed by a 16-bit byte length. <c>null</c> is encoded as empty string.
    /// Buffer space is validated before writing the length prefix to avoid partial writes.
    /// </summary>
    /// <param name="value">String to encode as UTF-8, or <c>null</c> (written as empty).</param>
    /// <exception cref="ArgumentOutOfRangeException">UTF-8 byte length exceeds 65535.</exception>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteString16(string? value)
    {
        value ??= string.Empty;
        int byteCount = Encoding.UTF8.GetByteCount(value);
        if ((uint)byteCount > ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(value), "UTF-8 byte length exceeds 65535.");
        Ensure(2 + byteCount);
        WriteUInt16((ushort)byteCount);
        if (byteCount > 0)
            _position += Encoding.UTF8.GetBytes(value, _buffer.Slice(_position, byteCount));
    }

    /// <summary>
    /// Writes a UTF-8 string prefixed by a 16-bit byte length where <c>0xFFFF</c> represents <c>null</c>
    /// and <c>0</c> represents an empty string.
    /// </summary>
    /// <param name="value">String to encode as UTF-8, or <c>null</c>.</param>
    /// <exception cref="ArgumentOutOfRangeException">UTF-8 byte length exceeds 65534.</exception>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WriteString16OrNull(string? value)
    {
        if (value is null)
        {
            WriteUInt16(0xFFFF);
            return;
        }
        int byteCount = Encoding.UTF8.GetByteCount(value);
        if ((uint)byteCount >= ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(value), "UTF-8 byte length must be at most 65534 when using null sentinel.");
        Ensure(2 + byteCount);
        WriteUInt16((ushort)byteCount);
        if (byteCount > 0)
            _position += Encoding.UTF8.GetBytes(value, _buffer.Slice(_position, byteCount));
    }

    // ----- length reservation & framing -----

    /// <summary>Handle returned by <see cref="BeginFrame16"/> referencing a reserved 16-bit length field.</summary>
    public readonly struct Frame16
    {
        private readonly int _markPlusOne;
        internal Frame16(int mark) => _markPlusOne = mark + 1;
        internal bool IsValid => _markPlusOne > 0;

        /// <summary>Buffer offset of the reserved 2-byte length header.</summary>
        /// <exception cref="InvalidOperationException">This instance was not created by <see cref="BeginFrame16"/>.</exception>
        public int Mark => IsValid ? _markPlusOne - 1 : throw new InvalidOperationException("Frame16 was not initialized via BeginFrame16().");
    }

    /// <summary>Reserves and zeroes <paramref name="size"/> bytes so pooled buffer data cannot leak.</summary>
    /// <param name="size">Number of bytes to reserve (must be non-negative).</param>
    /// <returns>Start offset of the reserved region for later backfill.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="size"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int Reserve(int size)
    {
        Ensure(size);
        int mark = _position;
        if (size > 0)
            _buffer.Slice(mark, size).Clear();
        _position += size;
        return mark;
    }

    /// <summary>Writes a little-endian <see cref="ushort"/> at a previously written offset <paramref name="mark"/>.</summary>
    /// <param name="mark">Offset in <c>[0, Position - 2]</c>.</param>
    /// <param name="value">Value to write.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mark"/> is outside already written bytes.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void BackfillUInt16(int mark, ushort value)
    {
        if (mark < 0 || mark > _position - 2)
            throw new ArgumentOutOfRangeException(nameof(mark), "Mark must point inside already written buffer.");
        BinaryPrimitives.WriteUInt16LittleEndian(_buffer.Slice(mark), value);
    }

    /// <summary>Writes a little-endian <see cref="uint"/> at a previously written offset <paramref name="mark"/>.</summary>
    /// <param name="mark">Offset in <c>[0, Position - 4]</c>.</param>
    /// <param name="value">Value to write.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mark"/> is outside already written bytes.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void BackfillUInt32(int mark, uint value)
    {
        if (mark < 0 || mark > _position - 4)
            throw new ArgumentOutOfRangeException(nameof(mark), "Mark must point inside already written buffer.");
        BinaryPrimitives.WriteUInt32LittleEndian(_buffer.Slice(mark), value);
    }

    /// <summary>Reserves a 2-byte length header and returns a sentinel-guarded <see cref="Frame16"/> handle.</summary>
    /// <returns>Frame handle to pass to <see cref="EndFrame16"/>.</returns>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Frame16 BeginFrame16() => new(Reserve(2));

    /// <summary>Backfills the payload byte count written since <paramref name="frame"/> was opened.</summary>
    /// <param name="frame">Handle returned by <see cref="BeginFrame16"/>.</param>
    /// <exception cref="InvalidOperationException"><paramref name="frame"/> is uninitialized.</exception>
    /// <exception cref="OverflowException">Frame payload exceeds 65535 bytes.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void EndFrame16(Frame16 frame)
    {
        int mark = frame.Mark;
        ushort size = checked((ushort)(_position - (mark + 2)));
        BackfillUInt16(mark, size);
    }

    // ----- utility -----

    /// <summary>Advances and zeroes <paramref name="count"/> bytes so pooled buffer data cannot leak.</summary>
    /// <param name="count">Number of bytes to advance (must be non-negative).</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Skip(int count)
    {
        Ensure(count);
        if (count > 0)
            _buffer.Slice(_position, count).Clear();
        _position += count;
    }

    /// <summary>Pads output with zeros until <see cref="Position"/> is a multiple of <paramref name="multiple"/> (must be a power of 2).</summary>
    /// <param name="multiple">Positive power-of-two alignment boundary.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="multiple"/> is not a positive power of two.</exception>
    /// <exception cref="InvalidOperationException">Insufficient buffer capacity for padding.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Align(int multiple)
    {
        if (multiple <= 0 || (multiple & (multiple - 1)) != 0)
            throw new ArgumentOutOfRangeException(nameof(multiple), "Alignment must be a positive power of two.");
        int pad = (-_position) & (multiple - 1);
        if (pad > 0)
        {
            Ensure(pad);
            _buffer.Slice(_position, pad).Clear();
            _position += pad;
        }
    }
}
