using System.Diagnostics;

namespace PGG.Net.Wire;

/// <summary>
/// Lightweight 16-bit RTT-compensated clock-offset estimator for synchronizing a client
/// clock against a server clock over compact <c>ushort</c> wire timestamps.
/// Valid when <c>|serverMs - clientMs| + rtt/2 &lt;= 32767 ms</c> (or when consuming only
/// the wrapping 16-bit <see cref="ServerNow16"/> value).
/// </summary>
public sealed class TimeSync
{
    public const int DefaultMaxRttMs = 30_000;

    private readonly Func<long> _clockMs;
    private readonly int _maxRttMs;
    private volatile int _deltaMs;

    /// <summary>Creates a <see cref="TimeSync"/> using a monotonic millisecond clock (or caller-supplied clock).</summary>
    public TimeSync(Func<long>? clockMs = null, int maxRttMs = DefaultMaxRttMs)
    {
        if (maxRttMs < 0)
            throw new ArgumentOutOfRangeException(nameof(maxRttMs));

        _clockMs = clockMs ?? MonotonicNowMs;
        _maxRttMs = maxRttMs;
    }

    /// <summary>Estimated offset (<c>serverMs - clientMs</c>) in milliseconds modulo 65536 (within [-32768, +32767]).</summary>
    public int DeltaMs => _deltaMs;

    /// <summary>Current estimated server millisecond timestamp (accurate modulo 65536 if clocks differ by &gt; 32.767s).</summary>
    public long ServerNowMs => _clockMs() + _deltaMs;

    /// <summary>Current estimated server timestamp truncated to 16 bits for wire headers.</summary>
    public ushort ServerNow16 => SequenceMath.Ms16(ServerNowMs);

    /// <summary>
    /// Updates clock offset from a handshake response using one-way half-RTT compensation.
    /// Rejects negative or excessive RTT samples (greater than <c>maxRttMs</c>) without mutating <see cref="DeltaMs"/>.
    /// </summary>
    public bool UpdateFromHandshake(ushort serverTime16, ushort clientTimeSent16, long sentAtMs, long receivedAtMs)
    {
        if (receivedAtMs < sentAtMs)
            return false;

        // Compute unsigned difference safely without signed long overflow.
        ulong rtt = unchecked((ulong)receivedAtMs - (ulong)sentAtMs);
        if (rtt > (ulong)_maxRttMs)
            return false;

        int delta = SequenceMath.ShortDiff16(serverTime16, clientTimeSent16);
        _deltaMs = delta - (int)(rtt / 2UL);
        return true;
    }

    /// <summary>Default monotonic millisecond clock safe from wall-clock NTP jumps.</summary>
    public static long MonotonicNowMs() =>
        (long)(Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency);
}
