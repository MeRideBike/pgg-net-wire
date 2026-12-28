using PGG.Net.Wire;
using Xunit;

namespace PGG.Net.Wire.Tests;

public sealed class SeqWindowTests
{
    [Fact]
    public void FirstAccepts()
    {
        var w = new SeqWindow(64);
        Assert.True(w.TryAccept(10, out var buffered));
        Assert.False(buffered);
        Assert.Equal(SeqRejectReason.None, w.LastReject);
    }

    [Fact]
    public void StrictlyIncreasingWithinWindow_Accepts()
    {
        var w = new SeqWindow(4);
        Assert.True(w.TryAccept(100, out _));
        Assert.True(w.TryAccept(101, out _));
        Assert.True(w.TryAccept(104, out _));
    }

    [Fact]
    public void Duplicate_Rejects_WithReason()
    {
        var w = new SeqWindow(64);
        Assert.True(w.TryAccept(200, out _));
        Assert.False(w.TryAccept(200, out _));
        Assert.Equal(SeqRejectReason.Duplicate, w.LastReject);
        Assert.Equal("duplicate", w.LastRejectReason);
    }

    [Fact]
    public void TooFarAhead_Rejects_WithReason()
    {
        var w = new SeqWindow(64, initial: 0, maxForwardJump: 2048);
        Assert.True(w.TryAccept(10, out _));
        Assert.False(w.TryAccept((ushort)(10 + 3000), out _));
        Assert.Equal(SeqRejectReason.TooFarAhead, w.LastReject);
        Assert.Equal("too-far-ahead", w.LastRejectReason);
    }

    [Fact]
    public void WrapAroundForward_Accepts()
    {
        var w = new SeqWindow(8, initial: 0xFFFD);
        Assert.True(w.TryAccept(0xFFFE, out _));
        Assert.True(w.TryAccept(0xFFFF, out _));
        Assert.True(w.TryAccept(0x0001, out _));
    }

    [Fact]
    public void BehindWithinWindow_AcceptsOnce_ThenDuplicate()
    {
        var w = new SeqWindow(8);
        Assert.True(w.TryAccept(500, out _));

        Assert.True(w.TryAccept(499, out var buffered));
        Assert.True(buffered);
        Assert.Equal("ok", w.LastRejectReason);

        Assert.False(w.TryAccept(499, out _));
        Assert.Equal(SeqRejectReason.Duplicate, w.LastReject);
    }

    [Fact]
    public void StaleBehindBeyondWindow_Rejected()
    {
        var w = new SeqWindow(4);
        Assert.True(w.TryAccept(50, out _));
        Assert.True(w.TryAccept(51, out _));
        Assert.True(w.TryAccept(52, out _));
        Assert.True(w.TryAccept(53, out _));

        Assert.False(w.TryAccept(49, out _));
        Assert.Equal(SeqRejectReason.Stale, w.LastReject);
        Assert.Equal("stale", w.LastRejectReason);
    }

    [Fact]
    public void WrapAround_StaleBehind_Rejected()
    {
        var w = new SeqWindow(8, initial: 65535);
        Assert.True(w.TryAccept(0, out _));
        Assert.True(w.TryAccept(1, out _));

        Assert.False(w.TryAccept(65526, out _));
        Assert.Equal(SeqRejectReason.Stale, w.LastReject);
    }

    [Fact]
    public void WindowSize64_ShiftsBitmapWithoutWrappingMaskToZero()
    {
        // Regression test: in C#, (1UL << 64) wraps shift count to 0, causing ((1UL << 64) - 1) == 0.
        var w = new SeqWindow(64);
        Assert.True(w.TryAccept(100, out _));
        Assert.True(w.TryAccept(110, out _)); // shifts bitmap by 10; 100 must remain marked as seen!

        Assert.False(w.TryAccept(100, out _));
        Assert.Equal(SeqRejectReason.Duplicate, w.LastReject);

        // Unseen packet 63 behind max (47) is still inside window; 64 behind (46) is stale.
        Assert.True(w.TryAccept(47, out var buffered));
        Assert.True(buffered);
        Assert.False(w.TryAccept(46, out _));
        Assert.Equal(SeqRejectReason.Stale, w.LastReject);
    }

    [Fact]
    public void Reset_ClearsHistoryAndAllowsReplay()
    {
        var w = new SeqWindow(16);
        Assert.True(w.TryAccept(10, out _));
        Assert.False(w.TryAccept(10, out _));

        w.Reset(initial: 10);
        Assert.True(w.TryAccept(10, out _));
        Assert.Equal(SeqRejectReason.None, w.LastReject);
    }

    [Fact]
    public void InvalidMaxForwardJump_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SeqWindow(16, maxForwardJump: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SeqWindow(16, maxForwardJump: 40_000));
    }

    [Fact]
    public void UninitializedWindow_AcceptsAnyFirstPacketWithoutPhantomDuplicateOrBuffered()
    {
        var w = new SeqWindow(64, initial: 0);
        Assert.False(w.IsInitialized);

        Assert.True(w.TryAccept(65535, out var buffered));
        Assert.False(buffered);
        Assert.True(w.IsInitialized);

        Assert.False(w.TryAccept(65535, out _));
        Assert.Equal(SeqRejectReason.Duplicate, w.LastReject);

        w.Reset(initial: 10);
        Assert.False(w.IsInitialized);
        Assert.True(w.TryAccept(9, out var bufferedAfterReset));
        Assert.False(bufferedAfterReset);
    }
}
