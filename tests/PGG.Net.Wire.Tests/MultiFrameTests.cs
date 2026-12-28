using PGG.Net.Wire;
using Xunit;

namespace PGG.Net.Wire.Tests;

public sealed class MultiFrameTests
{
    [Fact]
    public void EncodeTryDecode_RoundTripsSubframesWithoutCopy()
    {
        var f1 = new ReadOnlyMemory<byte>(new byte[] { 0x10, 1, 2, 3 });
        var f2 = new ReadOnlyMemory<byte>(new byte[] { 0x20, 9 });
        byte[] buf = new byte[64];

        int n = MultiFrame.Encode(buf, new[] { f1, f2 });

        var seen = new List<byte[]>();
        bool ok = MultiFrame.TryDecode(buf.AsSpan(0, n), span => seen.Add(span.ToArray()), out int count);

        Assert.True(ok);
        Assert.Equal(2, count);
        Assert.Equal(f1.ToArray(), seen[0]);
        Assert.Equal(f2.ToArray(), seen[1]);
    }

    [Fact]
    public void TryEncode_EmptyBatch_AndCustomOpCode_AndAllowZeroFirstByte()
    {
        byte[] buf = new byte[32];
        Assert.True(MultiFrame.TryEncode(buf, ReadOnlySpan<ReadOnlyMemory<byte>>.Empty, out int emptyLen, opCode: 0x55));
        Assert.Equal(1, emptyLen);
        Assert.True(MultiFrame.TryDecode(buf.AsSpan(0, emptyLen), _ => { }, out int c0, expectedOpCode: 0x55));
        Assert.Equal(0, c0);

        ReadOnlyMemory<byte>[] zeroFirst = { new byte[] { 0x00, 0x01 } };
        Assert.False(MultiFrame.TryEncode(buf, zeroFirst, out int wBad));
        Assert.Equal(0, wBad);
        Assert.True(MultiFrame.TryEncode(buf, zeroFirst, out int wOk, opCode: 0x55, requireNonZeroFirstByte: false));
        Assert.True(MultiFrame.TryDecode(buf.AsSpan(0, wOk), _ => { }, out int c1, expectedOpCode: 0x55, requireNonZeroFirstByte: false));
        Assert.Equal(1, c1);
    }

    [Fact]
    public void TryEncode_InsufficientBuffer_LeavesDestinationUntouched()
    {
        byte[] dst = { 0xAA, 0xBB, 0xCC };
        ReadOnlyMemory<byte>[] sub = { new byte[] { 0x10, 0x20, 0x30 } };

        Assert.False(MultiFrame.TryEncode(dst, sub, out int written));
        Assert.Equal(0, written);
        Assert.Equal(new byte[] { 0xAA, 0xBB, 0xCC }, dst);

        Assert.Throws<InvalidOperationException>(() => MultiFrame.Encode(dst, sub));
    }

    [Fact]
    public void Encode_EmptyOrOversizeSubframe_Throws()
    {
        byte[] buf = new byte[70_000];
        Assert.Throws<ArgumentException>(() => MultiFrame.Encode(buf, new ReadOnlyMemory<byte>[] { Array.Empty<byte>() }));
        Assert.Throws<ArgumentException>(() => MultiFrame.Encode(buf, new ReadOnlyMemory<byte>[] { new byte[65_536] }));
    }

    [Fact]
    public void TryDecode_MalformedTrailingSubframe_InvokesZeroCallbacks()
    {
        byte[] bad =
        {
            MultiFrame.DefaultOpCode,
            0x02, 0x00, 0x10, 0xAA,
            0x0A, 0x00, 0x20, 0xBB
        };

        int callbacks = 0;
        bool ok = MultiFrame.TryDecode(bad, _ => callbacks++, out int count);

        Assert.False(ok);
        Assert.Equal(0, count);
        Assert.Equal(0, callbacks);
    }

    [Fact]
    public void TryDecode_RejectsWrongOpCode_ZeroLengthSubframe_AndZeroSubframeOpCode()
    {
        Assert.False(MultiFrame.TryDecode(Array.Empty<byte>(), _ => { }));
        Assert.False(MultiFrame.TryDecode(new byte[] { 0x01, 0x01, 0x00, 0x10 }, _ => { }));
        Assert.False(MultiFrame.TryDecode(new byte[] { MultiFrame.DefaultOpCode, 0x00, 0x00 }, _ => { }));
        Assert.False(MultiFrame.TryDecode(new byte[] { MultiFrame.DefaultOpCode, 0x01, 0x00, 0x00 }, _ => { }));
    }

    [Fact]
    public void Decode_AllocatingOverload_ReturnsSubframeCount()
    {
        var f1 = new ReadOnlyMemory<byte>(new byte[] { 0x11, 0x22 });
        byte[] buf = new byte[32];
        int n = MultiFrame.Encode(buf, new[] { f1 });

        var list = new List<ReadOnlyMemory<byte>>();
        int count = MultiFrame.Decode(buf.AsSpan(0, n), m => list.Add(m));

        Assert.Equal(1, count);
        Assert.Equal(f1.ToArray(), list[0].ToArray());
    }

    [Fact]
    public void Decode_MalformedTrailingSubframe_ThrowsWithoutInvokingCallbacks()
    {
        byte[] bad =
        {
            MultiFrame.DefaultOpCode,
            0x02, 0x00, 0x10, 0xAA,
            0x0A, 0x00, 0x20, 0xBB
        };

        int callbacks = 0;
        Assert.Throws<ArgumentException>(() => MultiFrame.Decode(bad, _ => callbacks++));
        Assert.Equal(0, callbacks);
    }

    [Fact]
    public void NullArguments_ThrowArgumentNullException()
    {
        byte[] buf = new byte[16];
        Assert.Throws<ArgumentNullException>(() => MultiFrame.Encode(buf, (ReadOnlyMemory<byte>[])null!));
        Assert.Throws<ArgumentNullException>(() => MultiFrame.TryEncode(buf, (ReadOnlyMemory<byte>[])null!, out _));
        Assert.Throws<ArgumentNullException>(() => MultiFrame.TryDecode(buf, null!));
        Assert.Throws<ArgumentNullException>(() => MultiFrame.Decode(buf, null!));
    }
}
