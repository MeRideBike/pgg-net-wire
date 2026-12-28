using PGG.Net.Wire;
using Xunit;

namespace PGG.Net.Wire.Tests;

public sealed class SeqWindowTests
{
    [Fact]
    public void FirstAccepts_AndClearsLastReject()
    {
        var w = new SeqWindow(64);
        Assert.True(w.TryAccept(10, out var buffered));
        Assert.False(buffered);
        Assert.Equal(SeqRejectReason.None, w.LastReject);

        Assert.False(w.TryAccept(10, out _));
        Assert.Equal(SeqRejectReason.Duplicate, w.LastReject);

        Assert.True(w.TryAccept(11, out _));
        Assert.Equal(SeqRejectReason.None, w.LastReject);
        Assert.Equal("ok", w.LastRejectReason);
    }

    [Fact]
    public void InvalidWindowSize_AndMaxForwardJump_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SeqWindow(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SeqWindow(-5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SeqWindow(65));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SeqWindow(16, maxForwardJump: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SeqWindow(16, maxForwardJump: 32_768));
    }

    [Fact]
    public void WindowSize1_AcceptsOnlyStrictlyNewer()
    {
        var w = new SeqWindow(1);
        Assert.True(w.TryAccept(50, out _));
        Assert.False(w.TryAccept(50, out _));
        Assert.Equal(SeqRejectReason.Duplicate, w.LastReject);
        Assert.False(w.TryAccept(49, out _));
        Assert.Equal(SeqRejectReason.Stale, w.LastReject);
        Assert.True(w.TryAccept(51, out _));
    }

    [Fact]
    public void MaxForwardJump_ExactBoundary_AndHalfRangeStaleEdge()
    {
        var w = new SeqWindow(8, maxForwardJump: 100);
        Assert.True(w.TryAccept(10, out _));
        Assert.False(w.TryAccept(111, out _));
        Assert.Equal(SeqRejectReason.TooFarAhead, w.LastReject);
        Assert.True(w.TryAccept(110, out _)); // exact boundary accepted, full bitmap reset

        // 0x8000 (32768) ahead wraps to -32768 behind -> Stale
        var wMax = new SeqWindow(8, maxForwardJump: short.MaxValue);
        Assert.True(wMax.TryAccept(0, out _));
        Assert.False(wMax.TryAccept(0x8000, out _));
        Assert.Equal(SeqRejectReason.Stale, wMax.LastReject);
    }

    [Fact]
    public void WrapAround_Forward_OutOfOrder_AndStaleBehind()
    {
        var w = new SeqWindow(8, initial: 65535);
        Assert.False(w.IsInitialized);
        Assert.Equal((ushort)65535, w.MaxAccepted); // diagnostic initial before first packet

        Assert.True(w.TryAccept(0, out _));
        Assert.True(w.TryAccept(2, out _));
        Assert.True(w.TryAccept(65535, out var buffered)); // behind across wrap boundary
        Assert.True(buffered);
        Assert.False(w.TryAccept(65535, out _));
        Assert.Equal(SeqRejectReason.Duplicate, w.LastReject);

        Assert.False(w.TryAccept(65526, out _));
        Assert.Equal(SeqRejectReason.Stale, w.LastReject);
    }

    [Fact]
    public void WindowSize64_ShiftsBitmapWithoutWrappingMaskToZero()
    {
        var w = new SeqWindow(64);
        Assert.True(w.TryAccept(100, out _));
        Assert.True(w.TryAccept(110, out _));

        Assert.False(w.TryAccept(100, out _));
        Assert.Equal(SeqRejectReason.Duplicate, w.LastReject);

        Assert.True(w.TryAccept(47, out var buffered));
        Assert.True(buffered);
        Assert.False(w.TryAccept(46, out _));
        Assert.Equal(SeqRejectReason.Stale, w.LastReject);
    }

    [Fact]
    public void Reset_AndUninitializedBehavior()
    {
        var w = new SeqWindow(64, initial: 0);
        Assert.False(w.IsInitialized);
        Assert.True(w.TryAccept(65535, out var buffered));
        Assert.False(buffered);
        Assert.True(w.IsInitialized);

        w.Reset(initial: 10);
        Assert.False(w.IsInitialized);
        Assert.Equal((ushort)10, w.MaxAccepted);
        Assert.True(w.TryAccept(9, out var bufferedAfterReset));
        Assert.False(bufferedAfterReset);
    }
}
