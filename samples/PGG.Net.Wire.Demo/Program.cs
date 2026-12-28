using System.Buffers.Binary;
using System.Text;

namespace PGG.Net.Wire.Demo;

internal static class Program
{
    private readonly record struct PlayerMove(ushort Sequence, int DeltaX, int DeltaY, bool Sprinting);

    private sealed class PlayerMoveCodec : IPacketCodec<PlayerMove>
    {
        public byte OpCode => 0x10;

        public int Encode(Span<byte> destination, in PlayerMove message)
        {
            var w = new PacketWriter(destination);
            w.WriteByte(OpCode);
            w.WriteUInt16(message.Sequence);
            w.WriteVarInt32(message.DeltaX);
            w.WriteVarInt32(message.DeltaY);
            w.WriteBool(message.Sprinting);
            return w.Written;
        }

        public bool TryDecode(ReadOnlySpan<byte> source, out PlayerMove message)
        {
            var r = new PacketReader(source);
            if (!r.TryReadByte(out var op) || op != OpCode ||
                !r.TryReadUInt16(out var seq) ||
                !r.TryReadVarInt32(out var dx) ||
                !r.TryReadVarInt32(out var dy) ||
                !r.TryReadBool(out var sprint) ||
                r.Remaining != 0)
            {
                message = default;
                return false;
            }

            message = new PlayerMove(seq, dx, dy, sprint);
            return true;
        }
    }

    private static void Main()
    {
        Console.WriteLine("=== PGG.Net.Wire Runnable Demo ===");
        Console.WriteLine();

        DemoCodecAndZeroAlloc();
        DemoMultiFrame();
        DemoCompressedFrameAndZipBombGuard();
        DemoSeqWindow();
        DemoTimeSync();
    }

    private static void DemoCodecAndZeroAlloc()
    {
        Console.WriteLine("1) IPacketCodec<PlayerMove> + Hex Dump + Zero-Alloc Proof");
        var codec = new PlayerMoveCodec();
        Span<byte> buf = stackalloc byte[32];
        var move = new PlayerMove(Sequence: 42, DeltaX: -12, DeltaY: 7, Sprinting: true);

        int written = codec.Encode(buf, in move);
        bool ok = codec.TryDecode(buf.Slice(0, written), out var decoded);
        Console.WriteLine($"   Encoded ({written} bytes): {Convert.ToHexString(buf.Slice(0, written))}");
        Console.WriteLine($"   Decoded ok={ok}: {decoded}");

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10_000; i++)
        {
            int n = codec.Encode(buf, in move);
            if (!codec.TryDecode(buf.Slice(0, n), out _))
                throw new InvalidOperationException("Codec round-trip failed.");
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine($"   10,000 encode+decode round-trips allocated: {allocated} bytes");
        if (allocated != 0)
            throw new InvalidOperationException($"Expected zero allocations, got {allocated} bytes.");
        Console.WriteLine();
    }

    private static void DemoMultiFrame()
    {
        Console.WriteLine("2) MultiFrame Batching (Two-Pass Zero-Alloc Decode)");
        ReadOnlyMemory<byte> sub1 = new byte[] { 0x10, 0x2A, 0x00, 0x17, 0x0E, 0x01 };
        ReadOnlyMemory<byte> sub2 = new byte[] { 0x01, 0x99 };
        Span<byte> datagram = stackalloc byte[64];

        if (!MultiFrame.TryEncode(datagram, [sub1, sub2], out int len))
            throw new InvalidOperationException("MultiFrame encode failed.");

        Console.WriteLine($"   Batched frame ({len} bytes): {Convert.ToHexString(datagram.Slice(0, len))}");
        int seen = 0;
        if (!MultiFrame.TryDecode(datagram.Slice(0, len), sf =>
            {
                seen++;
                Console.WriteLine($"   Subframe #{seen} ({sf.Length} bytes): op=0x{sf[0]:X2}");
            }, out int count) || count != 2 || seen != count)
        {
            throw new InvalidOperationException($"MultiFrame decode failed (count={count}, seen={seen}).");
        }
        Console.WriteLine($"   Total decoded subframes: {count}");
        Console.WriteLine();
    }

    private static void DemoCompressedFrameAndZipBombGuard()
    {
        Console.WriteLine("3) CompressedFrame (Brotli) + Forged-Header Zip-Bomb Rejection");
        byte[] snapshot = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("grass:12,stone:4,water:9;", 120)));
        byte[] wire = new byte[snapshot.Length + 64];

        if (!CompressedFrame.TryEncode(wire, snapshot, out int wireLen, quality: 4))
            throw new InvalidOperationException("CompressedFrame encode failed.");

        double ratio = (double)wireLen / snapshot.Length * 100.0;
        Console.WriteLine($"   Raw={snapshot.Length} B -> Wire={wireLen} B ({ratio:F1}%)");

        if (!CompressedFrame.TryDecodeToArray(wire.AsSpan(0, wireLen), out byte[] roundTrip))
            throw new InvalidOperationException("CompressedFrame decode failed.");
        Console.WriteLine($"   Round-trip exact match: {roundTrip.AsSpan().SequenceEqual(snapshot)}");

        byte[] forged = new byte[5];
        forged[0] = CompressedFrame.DefaultOpCode;
        BinaryPrimitives.WriteUInt32LittleEndian(forged.AsSpan(1), 500_000_000u);
        bool acceptedForged = CompressedFrame.TryDecodeToArray(forged, out _, maxDecompressedBytes: 64 * 1024);
        Console.WriteLine($"   5-byte forged 500 MB header accepted (cap 64 KiB): {acceptedForged}");
        Console.WriteLine();
    }

    private static void DemoSeqWindow()
    {
        Console.WriteLine("4) SeqWindow (16-bit Wrap-Safe Replay & Reorder Protection)");
        var window = new SeqWindow(windowSize: 64, initial: 0, maxForwardJump: 2048);
        ushort[] incoming = [65534, 65535, 1, 0, 65535, 4000, 60000];

        foreach (ushort seq in incoming)
        {
            bool accepted = window.TryAccept(seq, out bool outOfOrder);
            string status = accepted ? (outOfOrder ? "accepted (out-of-order)" : "accepted (new max)") : $"rejected ({window.LastRejectReason})";
            Console.WriteLine($"   seq={seq,5} -> {status}");
        }
        Console.WriteLine();
    }

    private static void DemoTimeSync()
    {
        Console.WriteLine("5) TimeSync (16-bit Half-RTT Clock Offset Estimator)");
        long localClockMs = 10_000;
        var sync = new TimeSync(() => localClockMs, maxRttMs: 5_000);

        // Simulated server is +500 ms ahead; RTT is 40 ms -> midpoint server time is 10,520 ms.
        bool accepted = sync.UpdateFromHandshake(serverTime16: SequenceMath.Ms16(10_520), clientTimeSent16: SequenceMath.Ms16(10_000), sentAtMs: 10_000, receivedAtMs: 10_040);
        Console.WriteLine($"   Handshake accepted={accepted}, DeltaMs={sync.DeltaMs} ms, ServerNow16={sync.ServerNow16}");

        // Excessive RTT sample rejected cleanly without mutating DeltaMs.
        bool rejected = sync.UpdateFromHandshake(serverTime16: 9999, clientTimeSent16: 0, sentAtMs: 10_000, receivedAtMs: 20_000);
        Console.WriteLine($"   10s RTT outlier accepted={rejected}, DeltaMs unchanged={sync.DeltaMs} ms");
    }
}
