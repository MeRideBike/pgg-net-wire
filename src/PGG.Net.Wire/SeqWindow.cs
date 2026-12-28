namespace PGG.Net.Wire;

/// <summary>Structured reason describing the outcome of <see cref="SeqWindow.TryAccept"/>.</summary>
public enum SeqRejectReason
{
    /// <summary>Packet was accepted (not rejected).</summary>
    None = 0,

    /// <summary>Sequence number was already accepted within the active window.</summary>
    Duplicate = 1,

    /// <summary>Sequence number fell behind the sliding window horizon.</summary>
    Stale = 2,

    /// <summary>Sequence number jumped farther ahead than <see cref="SeqWindow.MaxForwardJump"/>.</summary>
    TooFarAhead = 3
}

/// <summary>
/// Per-connection sliding sequence acceptance window over wrap-safe 16-bit sequence numbers.
/// The first accepted packet initializes the window baseline (so no packet is falsely treated
/// as duplicate or stale before any packet arrives). Subsequent packets accept strictly increasing
/// sequences and in-window out-of-order packets exactly once; duplicates, stale packets behind
/// the window, and excessive forward leaps are rejected.
/// Not internally synchronized: use one instance per connection reader thread or synchronize externally.
/// </summary>
public sealed class SeqWindow
{
    /// <summary>Default maximum permitted forward jump (2048 sequence numbers).</summary>
    public const int DefaultMaxForwardJump = 2048;

    /// <summary>Minimum supported sliding window size in packets.</summary>
    public const int MinWindowSize = 1;

    /// <summary>Maximum supported sliding window size in packets.</summary>
    public const int MaxWindowSize = 64;

    private readonly int _windowSize;
    private readonly int _maxForwardJump;
    private readonly ulong _historyMask;
    private bool _initialized;
    private ushort _max;
    private ulong _bitmap;

    /// <summary>True once at least one packet has been accepted since construction or last <see cref="Reset"/>.</summary>
    public bool IsInitialized => _initialized;

    /// <summary>Structured rejection code from the most recent <see cref="TryAccept"/> call.</summary>
    public SeqRejectReason LastReject { get; private set; } = SeqRejectReason.None;

    /// <summary>Human-readable reason from the most recent call: <c>"ok"</c>, <c>"duplicate"</c>, <c>"stale"</c>, or <c>"too-far-ahead"</c>.</summary>
    public string LastRejectReason => LastReject switch
    {
        SeqRejectReason.Duplicate => "duplicate",
        SeqRejectReason.Stale => "stale",
        SeqRejectReason.TooFarAhead => "too-far-ahead",
        _ => "ok"
    };

    /// <summary>
    /// Highest accepted sequence number when <see cref="IsInitialized"/> is <c>true</c>;
    /// otherwise returns the diagnostic <c>initial</c> value passed to the constructor or <see cref="Reset"/>.
    /// </summary>
    public ushort MaxAccepted => _max;

    /// <summary>Configured sliding history depth in packets (<c>1..64</c>).</summary>
    public int WindowSize => _windowSize;

    /// <summary>Maximum allowed forward jump before rejecting with <see cref="SeqRejectReason.TooFarAhead"/>.</summary>
    public int MaxForwardJump => _maxForwardJump;

    /// <summary>Creates a new sequence window.</summary>
    /// <param name="windowSize">Sliding history size in packets (<c>1..64</c>).</param>
    /// <param name="initial">Initial diagnostic value returned by <see cref="MaxAccepted"/> before the first packet arrives.</param>
    /// <param name="maxForwardJump">Maximum allowed forward leap before rejection (<c>1..32767</c>).</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="windowSize"/> is outside <c>1..64</c>, or <paramref name="maxForwardJump"/> is outside <c>1..32767</c>.</exception>
    public SeqWindow(int windowSize, ushort initial = 0, int maxForwardJump = DefaultMaxForwardJump)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(windowSize, MinWindowSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(windowSize, MaxWindowSize);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxForwardJump, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxForwardJump, short.MaxValue);

        _windowSize = windowSize;
        _maxForwardJump = maxForwardJump;
        // Avoid C# shift-count wrap when _windowSize == 64 (1UL << 64 evaluates to 1UL).
        _historyMask = _windowSize == 64 ? ulong.MaxValue : (1UL << _windowSize) - 1;
        _max = initial;
        _bitmap = 0UL;
        _initialized = false;
    }

    /// <summary>Attempts to accept <paramref name="seq"/> into the sliding window.</summary>
    /// <param name="seq">Incoming 16-bit sequence number.</param>
    /// <param name="buffered">True when accepted out-of-order inside the window; false when initializing or advancing <see cref="MaxAccepted"/>.</param>
    /// <returns><c>true</c> if accepted; otherwise <c>false</c> with <see cref="LastReject"/> populated.</returns>
    public bool TryAccept(ushort seq, out bool buffered)
    {
        buffered = false;
        LastReject = SeqRejectReason.None;

        if (!_initialized)
        {
            _initialized = true;
            _max = seq;
            _bitmap = 1UL;
            return true;
        }

        int diff = SequenceMath.ForwardDiff16(_max, seq);
        if (diff == 0)
        {
            LastReject = SeqRejectReason.Duplicate;
            return false;
        }

        if (diff > 0)
        {
            if (diff > _maxForwardJump)
            {
                LastReject = SeqRejectReason.TooFarAhead;
                return false;
            }

            _bitmap = diff >= _windowSize ? 0UL : (_bitmap << diff) & _historyMask;
            _max = seq;
            _bitmap |= 1UL;
            return true;
        }

        int behind = -diff;
        if (behind >= _windowSize)
        {
            LastReject = SeqRejectReason.Stale;
            return false;
        }

        ulong mask = 1UL << behind;
        if ((_bitmap & mask) != 0)
        {
            LastReject = SeqRejectReason.Duplicate;
            return false;
        }

        _bitmap |= mask;
        buffered = true;
        return true;
    }

    /// <summary>Resets window history so the next accepted packet establishes a fresh baseline.</summary>
    /// <param name="initial">Diagnostic value returned by <see cref="MaxAccepted"/> until the next packet arrives.</param>
    public void Reset(ushort initial = 0)
    {
        _initialized = false;
        _max = initial;
        _bitmap = 0UL;
        LastReject = SeqRejectReason.None;
    }
}
