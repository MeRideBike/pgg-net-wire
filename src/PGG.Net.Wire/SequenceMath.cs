using System.Runtime.CompilerServices;

namespace PGG.Net.Wire;

/// <summary>Wrap-safe 16-bit sequence and timestamp modular arithmetic helpers.</summary>
public static class SequenceMath
{
    /// <summary>Truncates a millisecond timestamp into a wrapping unsigned 16-bit wire value.</summary>
    /// <param name="milliseconds">Timestamp in milliseconds.</param>
    /// <returns>The low 16 bits of <paramref name="milliseconds"/>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ushort Ms16(long milliseconds) => (ushort)(milliseconds & 0xFFFF);

    /// <summary>
    /// Signed wrap-safe difference (<c>a - b</c>) over modulo-65536 values.
    /// Note that parameter order is <c>(a, b) → a - b</c>, whereas <see cref="ForwardDiff16"/>
    /// takes <c>(from, to) → to - from</c>.
    /// </summary>
    /// <param name="a">Minuend value.</param>
    /// <param name="b">Subtrahend value.</param>
    /// <returns>Signed difference in <c>[-32768, +32767]</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int ShortDiff16(ushort a, ushort b) => (short)(a - b);

    /// <summary>
    /// Forward distance from <paramref name="from"/> to <paramref name="to"/> modulo 65536
    /// using the half-range rule (<c>&gt; 0</c> ahead, <c>0</c> equal, <c>&lt; 0</c> behind).
    /// </summary>
    /// <param name="from">Baseline sequence number.</param>
    /// <param name="to">Target sequence number.</param>
    /// <returns>Signed forward delta in <c>[-32768, +32767]</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int ForwardDiff16(ushort from, ushort to)
    {
        int d = (to - from) & 0xFFFF;
        return d <= 0x7FFF ? d : d - 0x10000;
    }
}
