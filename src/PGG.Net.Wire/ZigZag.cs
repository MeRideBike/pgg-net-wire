using System.Runtime.CompilerServices;

namespace PGG.Net.Wire;

/// <summary>
/// ZigZag encoding helpers mapping signed integers to unsigned integers so small negative
/// values encode to small LEB128 varints (0 -> 0, -1 -> 1, 1 -> 2, -2 -> 3, ...).
/// </summary>
public static class ZigZag
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Encode16(short value)
    {
        int iv = value;
        return (uint)((iv << 1) ^ (iv >> 15));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static short Decode16(uint value) => (short)((value >> 1) ^ -(int)(value & 1));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Encode32(int value) => (uint)((value << 1) ^ (value >> 31));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Decode32(uint value) => (int)((value >> 1) ^ -(int)(value & 1));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong Encode64(long value) => (ulong)((value << 1) ^ (value >> 63));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static long Decode64(ulong value) => (long)((value >> 1) ^ (ulong)-(long)(value & 1));
}
