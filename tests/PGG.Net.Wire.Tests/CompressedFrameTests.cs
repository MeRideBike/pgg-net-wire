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
        Assert.True(wireLen < original.Length); // actually compressed

        Assert.True(CompressedFrame.TryDecodeToArray(wire.AsSpan(0, wireLen), out var decoded));
        Assert.Equal(original, decoded);
    }

    [Fact]
    public void TryEncodeAndDecode_EmptyPayload_Works()
    {
        byte[] wire = new byte[16];
        Assert.True(CompressedFrame.TryEncode(wire, ReadOnlySpan<byte>.Empty, out int wireLen));
        Assert.Equal(5, wireLen);

        Assert.True(CompressedFrame.TryDecodeToArray(wire.AsSpan(0, wireLen), out var decoded));
        Assert.Empty(decoded);
    }

    [Fact]
    public void TryDecode_RejectsDeclaredLengthOverCap_ZipBombGuard()
    {
        byte[] forged = new byte[16];
        forged[0] = CompressedFrame.DefaultOpCode;
        BinaryPrimitives.WriteUInt32LittleEndian(forged.AsSpan(1), 500_000_000u);

        Assert.False(CompressedFrame.TryDecodeToArray(forged, out var decoded, maxDecompressedBytes: 1024));
        Assert.Empty(decoded);
    }

    [Fact]
    public void TryDecode_RejectsCorruptedOrTrailingBytes()
    {
        byte[] original = Encoding.UTF8.GetBytes("hello world hello world hello world");
        byte[] wire = new byte[128];
        Assert.True(CompressedFrame.TryEncode(wire, original, out int wireLen));

        // Append trailing garbage byte
        wire[wireLen] = 0xFF;
        Assert.False(CompressedFrame.TryDecodeToArray(wire.AsSpan(0, wireLen + 1), out _));

        // Wrong opcode
        wire[0] = 0x05;
        Assert.False(CompressedFrame.TryDecodeToArray(wire.AsSpan(0, wireLen), out _));
    }

    [Fact]
    public void TryDecodeToArray_ForgedFiveByteLargeDeclaredLength_RejectedWithoutAllocation()
    {
        byte[] forged = new byte[5];
        forged[0] = CompressedFrame.DefaultOpCode;
        BinaryPrimitives.WriteUInt32LittleEndian(forged.AsSpan(1), 1024 * 1024u);

        Assert.False(CompressedFrame.TryDecodeToArray(forged, out var decoded));
        Assert.Empty(decoded);
    }

    [Fact]
    public void TryEncode_InvalidQualityOrWindow_ReturnsFalseAndLeavesHeaderUntouched()
    {
        byte[] dst = new byte[32];
        Array.Fill(dst, (byte)0xAA);
        Assert.False(CompressedFrame.TryEncode(dst, Encoding.UTF8.GetBytes("hi"), out int w1, quality: 99));
        Assert.Equal(0, w1);
        Assert.Equal((byte)0xAA, dst[0]);

        Assert.False(CompressedFrame.TryEncode(dst, Encoding.UTF8.GetBytes("hi"), out int w2, window: 5));
        Assert.Equal(0, w2);
        Assert.Equal((byte)0xAA, dst[0]);
    }

    [Fact]
    public void TryDecode_SpanOverload_AndUnderDeclaredBomb_WorkSafely()
    {
        byte[] original = Encoding.UTF8.GetBytes(new string('A', 2000));
        byte[] wire = new byte[256];
        Assert.True(CompressedFrame.TryEncode(wire, original, out int wireLen));

        // Exact-fit span decode succeeds
        byte[] dst = new byte[original.Length];
        Assert.True(CompressedFrame.TryDecode(wire.AsSpan(0, wireLen), dst, out int written));
        Assert.Equal(original.Length, written);
        Assert.Equal(original, dst);

        // Under-declared length (stream actually expands to 2000, claims 100) rejected
        BinaryPrimitives.WriteUInt32LittleEndian(wire.AsSpan(1), 100u);
        Assert.False(CompressedFrame.TryDecodeToArray(wire.AsSpan(0, wireLen), out _));
    }
}
