using PGG.Net.Wire;
using Xunit;

namespace PGG.Net.Wire.Tests;

public sealed class AllocationAndCodecTests
{
    private readonly record struct PingMessage(uint Sequence, long TimestampMs);

    private sealed class PingCodec : IPacketCodec<PingMessage>
    {
        public byte OpCode => 0x01;

        public int Encode(Span<byte> destination, in PingMessage message)
        {
            var w = new PacketWriter(destination);
            w.WriteByte(OpCode);
            w.WriteVarUInt32(message.Sequence);
            w.WriteVarInt64(message.TimestampMs);
            return w.Written;
        }

        public bool TryDecode(ReadOnlySpan<byte> source, out PingMessage message)
        {
            var r = new PacketReader(source);
            if (!r.TryReadByte(out var op) || op != OpCode ||
                !r.TryReadVarUInt32(out var seq) ||
                !r.TryReadVarInt64(out var ts) ||
                r.Remaining != 0)
            {
                message = default;
                return false;
            }
            message = new PingMessage(seq, ts);
            return true;
        }
    }

    [Fact]
    public void IPacketCodec_RoundTrips_WithoutAllocation()
    {
        var codec = new PingCodec();
        Span<byte> buf = stackalloc byte[32];
        var msg = new PingMessage(42u, 123_456_789L);

        // Warm-up
        int n = codec.Encode(buf, in msg);
        Assert.True(codec.TryDecode(buf.Slice(0, n), out var decoded));
        Assert.Equal(msg, decoded);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            int len = codec.Encode(buf, in msg);
            if (!codec.TryDecode(buf.Slice(0, len), out var _))
                throw new InvalidOperationException("Decode failed.");
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0L, allocated);
    }

    [Fact]
    public void MultiFrame_TryEncodeAndTryDecode_AllocateZeroBytes()
    {
        byte[] wire = new byte[64];
        ReadOnlyMemory<byte>[] subframes =
        {
            new byte[] { 0x10, 1, 2, 3 },
            new byte[] { 0x20, 4, 5 }
        };
        int sum = 0;
        MultiFrame.ReadOnlySpanAction handler = sf => sum += sf[0];

        // Warm-up
        Assert.True(MultiFrame.TryEncode(wire, subframes.AsSpan(), out int n));
        Assert.True(MultiFrame.TryDecode(wire.AsSpan(0, n), handler, out _));

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            if (!MultiFrame.TryEncode(wire, subframes.AsSpan(), out int len) ||
                !MultiFrame.TryDecode(wire.AsSpan(0, len), handler, out _))
                throw new InvalidOperationException("MultiFrame round-trip failed.");
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0L, allocated);
        Assert.True(sum > 0);
    }

    [Fact]
    public void SeqWindow_AndTimeSync_HotPaths_AllocateZeroBytes()
    {
        var window = new SeqWindow(64);
        var sync = new TimeSync(() => 1000);

        // Warm-up
        window.TryAccept(1, out _);
        sync.UpdateFromHandshake(1020, 1000, 1000, 1040);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (ushort i = 2; i < 1002; i++)
        {
            window.TryAccept(i, out _);
            sync.UpdateFromHandshake(i, i, 1000, 1020);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0L, allocated);
    }
}
