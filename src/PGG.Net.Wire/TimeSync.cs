using System.Diagnostics;

namespace PGG.Net.Wire;

/// <summary>
/// Lightweight 16-bit RTT-compensated clock-offset estimator for synchronizing a client
/// clock against a server clock over compact <c>ushort</c> wire timestamps.
/// Exact when <c>|serverMs - clientMs| + rtt/2 &lt;= 32767 ms</c>; otherwise <see cref="DeltaMs"/>
/// wraps modulo 65536 into <c>[-32768, +32767]</c> so <see cref="ServerNow16"/> remains exact modulo 65536.
/// Thread-safe for concurrent reads of <see cref="DeltaMs"/>, <see cref="ServerNowMs"/>, and <see cref="ServerNow16"/>.
/// </summary>
public sealed class TimeSync
{
    /// <summary>Default maximum accepted round-trip time in milliseconds (30,000 ms).</summary>
    public const int DefaultMaxRttMs = 30_000;

    /// <summary>Upper bound permitted for <c>maxRttMs</c> so half-RTT never exceeds the 16-bit signed horizon (65,534 ms).</summary>
    public const int MaxAllowedRttMs = short.MaxValue * 2;

    private readonly Func<long> _clockMs;
    private readonly int _maxRttMs;
    private volatile int _deltaMs;

    /// <summary>Creates a <see cref="TimeSync"/> using a monotonic millisecond clock (or caller-supplied clock).</summary>
    /// <param name="clockMs">Optional monotonic millisecond clock callback; defaults to <see cref="MonotonicNowMs"/>.</param>
    /// <param name="maxRttMs">Maximum accepted handshake RTT in milliseconds (<c>0..65534</c>).</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxRttMs"/> is negative or exceeds <see cref="MaxAllowedRttMs"/>.</exception>
    public TimeSync(Func<long>? clockMs = null, int maxRttMs = DefaultMaxRttMs)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxRttMs);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxRttMs, MaxAllowedRttMs);

        _clockMs = clockMs ?? MonotonicNowMs;
        _maxRttMs = maxRttMs;
    }

    /// <summary>
    /// Estimated offset (<c>serverMs - clientMs</c>) in milliseconds wrapped modulo 65536
    /// and strictly guaranteed within <c>[-32768, +32767]</c>.
    /// </summary>
    public int DeltaMs => _deltaMs;

    /// <summary>Current estimated server millisecond timestamp (accurate modulo 65536 if clocks differ by &gt; 32.767s).</summary>
    public long ServerNowMs => _clockMs() + _deltaMs;

    /// <summary>Current estimated server timestamp truncated to 16 bits for wire headers.</summary>
    public ushort ServerNow16 => SequenceMath.Ms16(ServerNowMs);

    /// <summary>
    /// Updates clock offset from a handshake response using one-way half-RTT compensation.
    /// Rejects negative or excessive RTT samples (greater than <c>maxRttMs</c>) without mutating <see cref="DeltaMs"/>.
    /// </summary>
    /// <param name="serverTime16">Server timestamp (low 16 bits, ms) echoed in the handshake response.</param>
    /// <param name="clientTimeSent16">Client timestamp (low 16 bits, ms) sent in the handshake request.</param>
    /// <param name="sentAtMs">Local monotonic send timestamp in milliseconds.</param>
    /// <param name="receivedAtMs">Local monotonic receive timestamp in milliseconds.</param>
    /// <returns><c>true</c> if the sample was accepted and applied; otherwise <c>false</c>.</returns>
    public bool UpdateFromHandshake(ushort serverTime16, ushort clientTimeSent16, long sentAtMs, long receivedAtMs)
    {
        if (receivedAtMs < sentAtMs)
            return false;

        // Compute unsigned difference safely without signed long overflow.
        ulong rtt = unchecked((ulong)receivedAtMs - (ulong)sentAtMs);
        if (rtt > (ulong)_maxRttMs)
            return false;

        int delta = SequenceMath.ShortDiff16(serverTime16, clientTimeSent16);
        int halfRtt = (int)(rtt / 2UL);
        // Wrap modulo 65536 into [-32768, +32767] so DeltaMs always satisfies its 16-bit signed contract.
        _deltaMs = unchecked((short)(delta - halfRtt));
        return true;
    }

    /// <summary>
    /// Default monotonic millisecond clock safe from wall-clock NTP jumps and floating-point precision loss.
    /// </summary>
    /// <returns>Monotonic elapsed milliseconds derived from <see cref="Stopwatch.GetTimestamp"/>.</returns>
    public static long MonotonicNowMs() =>
        (long)((Int128)Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency);
}
