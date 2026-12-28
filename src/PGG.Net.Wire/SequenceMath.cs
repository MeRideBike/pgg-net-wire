using System.Runtime.CompilerServices;

namespace PGG.Net.Wire;

/// <summary>Wrap-safe 16-bit sequence and timestamp modular arithmetic helpers.</summary>
public static class SequenceMath
{
    /// <summary>Truncates a millisecond timestamp into a wrapping unsigned 16-bit wire value.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ushort Ms16(long milliseconds) => (ushort)(milliseconds & 0xFFFF);

    /// <summary>Signed wrap-safe difference (<c>a - b</c>) over modulo-65536 values.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int ShortDiff16(ushort a, ushort b) => (short)(a - b);

    /// <summary>
    /// Forward distance from <paramref name="from"/> to <paramref name="to"/> modulo 65536
    /// using the half-range rule (<c>&gt; 0</c> ahead, <c>0</c> equal, <c>&lt; 0</c> behind).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int ForwardDiff16(ushort from, ushort to)
    {
        int d = (to - from) & 0xFFFF;
        return d <= 0x7FFF ? d : d - 0x10000;
    }
}
