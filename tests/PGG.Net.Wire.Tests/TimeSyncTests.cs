using PGG.Net.Wire;
using Xunit;

namespace PGG.Net.Wire.Tests;

public sealed class TimeSyncTests
{
    [Fact]
    public void UpdateFromHandshake_CompensatesHalfRtt()
    {
        long now = 1000;
        var sync = new TimeSync(() => now);

        sync.UpdateFromHandshake(serverTime16: 1520, clientTimeSent16: 1000, sentAtMs: 1000, receivedAtMs: 1040);

        Assert.Equal(500, sync.DeltaMs);
        now = 2000;
        Assert.Equal(2500, sync.ServerNowMs);
        Assert.Equal((ushort)2500, sync.ServerNow16);
    }

    [Fact]
    public void UpdateFromHandshake_Handles16BitWraparound_AndKeepsDeltaInSigned16BitRange()
    {
        long now = 65500;
        var sync = new TimeSync(() => now);
        Assert.True(sync.UpdateFromHandshake(serverTime16: 64, clientTimeSent16: 65500, sentAtMs: 65500, receivedAtMs: 65500));
        Assert.Equal(100, sync.DeltaMs);

        // Regression test: delta = -32768, rtt = 30000 -> previously produced -47768.
        // Wrapped mod 65536 into [-32768, +32767] gives +17768, keeping ServerNow16 exact.
        Assert.True(sync.UpdateFromHandshake(serverTime16: 0, clientTimeSent16: 32768, sentAtMs: 1000, receivedAtMs: 31_000));
        Assert.InRange(sync.DeltaMs, short.MinValue, short.MaxValue);
        Assert.Equal(17_768, sync.DeltaMs);
    }

    [Fact]
    public void Constructor_ValidatesMaxRttMsBounds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TimeSync(maxRttMs: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TimeSync(maxRttMs: TimeSync.MaxAllowedRttMs + 1));

        var ok = new TimeSync(maxRttMs: TimeSync.MaxAllowedRttMs);
        Assert.True(ok.UpdateFromHandshake(1000, 1000, 0, TimeSync.MaxAllowedRttMs));
    }

    [Fact]
    public void UpdateFromHandshake_ExactMaxRttBoundary_AndNegativeOrOverflowRejected()
    {
        var sync = new TimeSync(() => 1000, maxRttMs: 5000);
        Assert.True(sync.UpdateFromHandshake(1200, 1000, sentAtMs: 1000, receivedAtMs: 6000));
        int prev = sync.DeltaMs;

        Assert.False(sync.UpdateFromHandshake(9999, 1000, sentAtMs: 1000, receivedAtMs: 6001));
        Assert.Equal(prev, sync.DeltaMs);

        Assert.False(sync.UpdateFromHandshake(9999, 1000, sentAtMs: 2000, receivedAtMs: 1500));
        Assert.Equal(prev, sync.DeltaMs);

        Assert.False(sync.UpdateFromHandshake(9999, 1000, sentAtMs: -10, receivedAtMs: long.MaxValue));
        Assert.Equal(prev, sync.DeltaMs);
    }

    [Fact]
    public void SequenceMath_AndMonotonicNowMs_Work()
    {
        Assert.Equal((ushort)0x1234, SequenceMath.Ms16(0x0001_1234L));
        Assert.Equal(2, SequenceMath.ShortDiff16(1, 65535));
        Assert.Equal(-2, SequenceMath.ShortDiff16(65535, 1));
        Assert.Equal(0, SequenceMath.ForwardDiff16(42, 42));
        Assert.Equal(2, SequenceMath.ForwardDiff16(65535, 1));
        Assert.Equal(-2, SequenceMath.ForwardDiff16(1, 65535));

        long t1 = TimeSync.MonotonicNowMs();
        long t2 = TimeSync.MonotonicNowMs();
        Assert.True(t1 >= 0);
        Assert.True(t2 >= t1);
    }
}
