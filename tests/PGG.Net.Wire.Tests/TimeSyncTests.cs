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

        // Client sent at 1000, server clock is +500ms ahead (1520 at midpoint when RTT=40ms), reply received at 1040.
        sync.UpdateFromHandshake(serverTime16: 1520, clientTimeSent16: 1000, sentAtMs: 1000, receivedAtMs: 1040);

        Assert.Equal(500, sync.DeltaMs);
        now = 2000;
        Assert.Equal(2500, sync.ServerNowMs);
        Assert.Equal((ushort)2500, sync.ServerNow16);
    }

    [Fact]
    public void UpdateFromHandshake_Handles16BitWraparound()
    {
        long now = 65500;
        var sync = new TimeSync(() => now);

        // Client sent 65500, server is +100ms ahead (wrapped -> 64), RTT=0.
        sync.UpdateFromHandshake(serverTime16: 64, clientTimeSent16: 65500, sentAtMs: 65500, receivedAtMs: 65500);

        Assert.Equal(100, sync.DeltaMs);
    }

    [Fact]
    public void SequenceMath_ForwardDiff16_HandlesWrapBoundaries()
    {
        Assert.Equal(0, SequenceMath.ForwardDiff16(42, 42));
        Assert.Equal(2, SequenceMath.ForwardDiff16(65535, 1));
        Assert.Equal(-2, SequenceMath.ForwardDiff16(1, 65535));
    }

    [Fact]
    public void UpdateFromHandshake_RejectsNegativeAndOverflowRttSamples()
    {
        var sync = new TimeSync(() => 1000, maxRttMs: 5000);
        Assert.True(sync.UpdateFromHandshake(1200, 1000, sentAtMs: 1000, receivedAtMs: 1000));
        Assert.Equal(200, sync.DeltaMs);

        // Negative RTT rejected; DeltaMs unchanged
        Assert.False(sync.UpdateFromHandshake(9999, 1000, sentAtMs: 2000, receivedAtMs: 1500));
        Assert.Equal(200, sync.DeltaMs);

        // Huge RTT (> int.MaxValue) rejected safely without wrapping negative
        Assert.False(sync.UpdateFromHandshake(9999, 1000, sentAtMs: -10, receivedAtMs: long.MaxValue));
        Assert.Equal(200, sync.DeltaMs);
    }
}
