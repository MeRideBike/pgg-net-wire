using System.Buffers.Binary;
using System.Text;
using PGG.Net.Wire;
using Xunit;

namespace PGG.Net.Wire.Tests;

public sealed class CompressedFrameTests
{
    [Fact]
    public void TryEncodeAndDecode_RoundTripsPayload()
    {
        byte[] original = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("tile-data-run-0123456789;", 200)));
        byte[] wire = new byte[original.Length + 64];

        Assert.True(CompressedFrame.TryEncode(wire, original, out int wireLen));
        Assert.True(wireLen < original.Length);

        Assert.True(CompressedFrame.TryDecodeToArray(wire.AsSpan(0, wireLen), out var decoded));
        Assert.Equal(original, decoded);
    }

    [Fact]
    public void TryEncodeAndDecode_LargePayload_ExceedsInitial64KiBScratchCap()
    {
        byte[] original = Encoding.UTF8.GetBytes(new string('Z', 100_000));
        byte[] wire = new byte[4096];
        Assert.True(CompressedFrame.TryEncode(wire, original, out int wireLen));
        Assert.True(CompressedFrame.TryDecodeToArray(wire.AsSpan(0, wireLen), out var decoded));
        Assert.Equal(original, decoded);
    }

    [Fact]
    public void TryEncodeAndDecode_EmptyPayload_AndTrailingGarbageRejected()
    {
        byte[] wire = new byte[16];
        Assert.True(CompressedFrame.TryEncode(wire, ReadOnlySpan<byte>.Empty, out int wireLen));
        Assert.Equal(5, wireLen);

        Assert.True(CompressedFrame.TryDecodeToArray(wire.AsSpan(0, wireLen), out var decoded));
        Assert.Empty(decoded);

        // Trailing garbage after declaredLen == 0 must fail
        wire[5] = 0xAA;
        Assert.False(CompressedFrame.TryDecodeToArray(wire.AsSpan(0, 6), out _));
        Assert.False(CompressedFrame.TryDecode(wire.AsSpan(0, 6), new byte[16], out _));
    }

    [Fact]
    public void TryDecode_CapExactBoundary_AndNegativeCap()
    {
        byte[] original = Encoding.UTF8.GetBytes("exact-cap-boundary-payload");
        byte[] wire = new byte[128];
        Assert.True(CompressedFrame.TryEncode(wire, original, out int wireLen));

        Assert.True(CompressedFrame.TryDecodeToArray(wire.AsSpan(0, wireLen), out _, maxDecompressedBytes: original.Length));
        Assert.False(CompressedFrame.TryDecodeToArray(wire.AsSpan(0, wireLen), out _, maxDecompressedBytes: original.Length - 1));
        Assert.False(CompressedFrame.TryDecodeToArray(wire.AsSpan(0, wireLen), out _, maxDecompressedBytes: -1));
        Assert.False(CompressedFrame.TryDecode(wire.AsSpan(0, wireLen), new byte[64], out _, maxDecompressedBytes: -1));
    }

    [Fact]
    public void TryDecode_RejectsDeclaredLengthOverCap_AndForgedHeader()
    {
        byte[] forged = new byte[16];
        forged[0] = CompressedFrame.DefaultOpCode;
        BinaryPrimitives.WriteUInt32LittleEndian(forged.AsSpan(1), 500_000_000u);
        Assert.False(CompressedFrame.TryDecodeToArray(forged, out var decoded, maxDecompressedBytes: 1024));
        Assert.Empty(decoded);

        byte[] fiveByte = new byte[5];
        fiveByte[0] = CompressedFrame.DefaultOpCode;
        BinaryPrimitives.WriteUInt32LittleEndian(fiveByte.AsSpan(1), 1024 * 1024u);
        Assert.False(CompressedFrame.TryDecodeToArray(fiveByte, out var d2));
        Assert.Empty(d2);
    }

    [Fact]
    public void TryEncode_Boundaries_QualityWindowDstLength_AndOverlap()
    {
        byte[] payload = Encoding.UTF8.GetBytes("hi");
        byte[] dst = new byte[32];
        Array.Fill(dst, (byte)0xAA);

        Assert.False(CompressedFrame.TryEncode(dst.AsSpan(0, 4), payload, out int w0));
        Assert.Equal(0, w0);

        // Destination >= 5 bytes but too small for compressed payload leaves header untouched.
        byte[] tooSmall = new byte[6];
        Array.Fill(tooSmall, (byte)0xCC);
        Assert.False(CompressedFrame.TryEncode(tooSmall, payload, out int wSmall));
        Assert.Equal(0, wSmall);
        Assert.Equal(new byte[] { 0xCC, 0xCC, 0xCC, 0xCC, 0xCC }, tooSmall[..5]);

        Assert.False(CompressedFrame.TryEncode(dst, payload, out _, quality: -1));
        Assert.True(CompressedFrame.TryEncode(dst, payload, out _, quality: 0));
        Assert.True(CompressedFrame.TryEncode(dst, payload, out _, quality: 11));
        Assert.False(CompressedFrame.TryEncode(dst, payload, out _, quality: 12));

        Assert.False(CompressedFrame.TryEncode(dst, payload, out _, window: 9));
        Assert.True(CompressedFrame.TryEncode(dst, payload, out _, window: 10));
        Assert.True(CompressedFrame.TryEncode(dst, payload, out _, window: 24));
        Assert.False(CompressedFrame.TryEncode(dst, payload, out _, window: 25));
        Assert.Equal(CompressedFrame.DefaultOpCode, dst[0]);

        byte[] fresh = new byte[32];
        Array.Fill(fresh, (byte)0xAA);
        Assert.False(CompressedFrame.TryEncode(fresh, payload, out _, quality: 99));
        Assert.Equal((byte)0xAA, fresh[0]);

        Assert.Throws<ArgumentException>(() => CompressedFrame.TryEncode(dst, dst.AsSpan(0, 4), out _));
        Assert.Throws<ArgumentException>(() => CompressedFrame.TryDecode(dst.AsSpan(0, 8), dst, out _));
    }

    [Fact]
    public void TryDecode_SpanFailureMatrix_AndUnderDeclaredBomb()
    {
        byte[] original = Encoding.UTF8.GetBytes(new string('A', 2000));
        byte[] wire = new byte[256];
        Assert.True(CompressedFrame.TryEncode(wire, original, out int wireLen));

        byte[] dst = new byte[original.Length];
        Assert.True(CompressedFrame.TryDecode(wire.AsSpan(0, wireLen), dst, out int written));
        Assert.Equal(original.Length, written);
        Assert.Equal(original, dst);

        // Wrong opcode, truncated header, insufficient dst, trailing bytes
        Assert.False(CompressedFrame.TryDecode(wire.AsSpan(0, wireLen), dst, out _, expectedOpCode: 0x05));
        Assert.False(CompressedFrame.TryDecode(wire.AsSpan(0, 4), dst, out _));
        Assert.False(CompressedFrame.TryDecode(wire.AsSpan(0, wireLen), dst.AsSpan(0, original.Length - 1), out _));
        wire[wireLen] = 0xFF;
        Assert.False(CompressedFrame.TryDecode(wire.AsSpan(0, wireLen + 1), dst, out _));
        Assert.False(CompressedFrame.TryDecodeToArray(wire.AsSpan(0, wireLen + 1), out _));

        // Under-declared length (stream actually expands to 2000, claims 100) rejected
        BinaryPrimitives.WriteUInt32LittleEndian(wire.AsSpan(1), 100u);
        Assert.False(CompressedFrame.TryDecodeToArray(wire.AsSpan(0, wireLen), out _));
        Assert.False(CompressedFrame.TryDecode(wire.AsSpan(0, wireLen), dst, out _));
    }
}
