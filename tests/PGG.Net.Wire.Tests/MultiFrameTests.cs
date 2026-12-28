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
    public void TryDecode_MalformedTrailingSubframe_InvokesZeroCallbacks()
    {
        // First subframe valid, second subframe claims length 10 but only has 2 bytes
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
    public void TryDecode_RejectsWrongOpCodeAndZeroSubframeOpCode()
    {
        Assert.False(MultiFrame.TryDecode(Array.Empty<byte>(), _ => { }));
        Assert.False(MultiFrame.TryDecode(new byte[] { 0x01, 0x01, 0x00, 0x10 }, _ => { }));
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
    public void Encode_NullSubframes_ThrowsArgumentNullException()
    {
        byte[] buf = new byte[16];
        Assert.Throws<ArgumentNullException>(() => MultiFrame.Encode(buf, (ReadOnlyMemory<byte>[])null!));
    }
}
