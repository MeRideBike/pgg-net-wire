using System.Runtime.CompilerServices;

namespace PGG.Net.Wire;

/// <summary>
/// ZigZag encoding helpers mapping signed integers to unsigned integers so small negative
/// values encode to small LEB128 varints (<c>0 → 0</c>, <c>-1 → 1</c>, <c>1 → 2</c>, <c>-2 → 3</c>, ...).
/// </summary>
public static class ZigZag
{
    /// <summary>Encodes a signed 16-bit integer into an unsigned ZigZag value in <c>[0, 65535]</c>.</summary>
    /// <param name="value">Signed 16-bit integer to encode.</param>
    /// <returns>Unsigned ZigZag representation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Encode16(short value)
    {
        int iv = value;
        return (uint)((iv << 1) ^ (iv >> 15));
    }

    /// <summary>Decodes an unsigned 16-bit ZigZag value back into a signed 16-bit integer.</summary>
    /// <param name="value">Unsigned ZigZag representation (must be <c>&lt;= 65535</c>).</param>
    /// <returns>Decoded signed 16-bit integer.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> exceeds <see cref="ushort.MaxValue"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static short Decode16(uint value)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, ushort.MaxValue);
        return (short)((value >> 1) ^ -(int)(value & 1));
    }

    /// <summary>Encodes a signed 32-bit integer into an unsigned 32-bit ZigZag value.</summary>
    /// <param name="value">Signed 32-bit integer to encode.</param>
    /// <returns>Unsigned 32-bit ZigZag representation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Encode32(int value) => (uint)((value << 1) ^ (value >> 31));

    /// <summary>Decodes an unsigned 32-bit ZigZag value back into a signed 32-bit integer.</summary>
    /// <param name="value">Unsigned 32-bit ZigZag representation.</param>
    /// <returns>Decoded signed 32-bit integer.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Decode32(uint value) => (int)((value >> 1) ^ -(int)(value & 1));

    /// <summary>Encodes a signed 64-bit integer into an unsigned 64-bit ZigZag value.</summary>
    /// <param name="value">Signed 64-bit integer to encode.</param>
    /// <returns>Unsigned 64-bit ZigZag representation.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong Encode64(long value) => (ulong)((value << 1) ^ (value >> 63));

    /// <summary>Decodes an unsigned 64-bit ZigZag value back into a signed 64-bit integer.</summary>
    /// <param name="value">Unsigned 64-bit ZigZag representation.</param>
    /// <returns>Decoded signed 64-bit integer.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static long Decode64(ulong value) => (long)((value >> 1) ^ (ulong)-(long)(value & 1));
}
