# Recipes & Usage Patterns

Practical copy-pasteable patterns for `PGG.Net.Wire`. All examples assume `using PGG.Net.Wire;`.

---

## 1. Define a Strongly Typed Non-Boxing Packet Codec

```csharp
public readonly record struct PlayerMove(ushort Sequence, int DeltaX, int DeltaY, bool Sprinting);

public sealed class PlayerMoveCodec : IPacketCodec<PlayerMove>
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
```

Checking `r.Remaining != 0` ensures trailing garbage cannot smuggle past your parser.

---

## 2. Batch Subframes into One Datagram (`MultiFrame`)

```csharp
ReadOnlyMemory<byte> move = new byte[] { 0x10, 0x01, 0x02, 0x04 };
ReadOnlyMemory<byte> ping = new byte[] { 0x01, 0x2A };
Span<byte> datagram = stackalloc byte[256];

// On C# 12+, [move, ping] binds to ReadOnlySpan<ReadOnlyMemory<byte>> with no array allocation.
// For older LangVersion, pass an explicit ReadOnlySpan<ReadOnlyMemory<byte>>.
if (MultiFrame.TryEncode(datagram, [move, ping], out int bytesWritten))
{
    bool ok = MultiFrame.TryDecode(
        datagram.Slice(0, bytesWritten),
        subframe =>
        {
            byte op = subframe[0];
            // Dispatch each subframe without heap allocation.
        },
        out int frameCount);
}
```

If any trailing subframe is truncated or invalid, `TryDecode` returns `false` and invokes **zero** callbacks.

---

## 3. Compress Large Snapshots Safely (`CompressedFrame`)

```csharp
using System.IO.Compression;

byte[] snapshot = GetChunkBytes();
using var pooled = PooledBuffer.Rent(BrotliEncoder.GetMaxCompressedLength(snapshot.Length) + 5);
Span<byte> wire = pooled.Memory.Span;

if (CompressedFrame.TryEncode(wire, snapshot, out int wireLen, quality: 4))
{
    var frame = wire.Slice(0, wireLen);

    // Server / hot-path decode into a caller-owned/pooled buffer (no output-buffer allocation per frame when reusing dst):
    using var outBuf = PooledBuffer.Rent(64 * 1024);
    Span<byte> dst = outBuf.Memory.Span;
    if (CompressedFrame.TryDecode(frame, dst, out int rawLen, maxDecompressedBytes: dst.Length))
    {
        ProcessSnapshot(dst.Slice(0, rawLen));
    }

    // Or decode to an exact-sized byte[] safely against forged-header LOH attacks:
    if (CompressedFrame.TryDecodeToArray(frame, out byte[] decoded, maxDecompressedBytes: 256 * 1024))
    {
        ProcessSnapshot(decoded);
    }
}
```

Remember: `PooledBuffer.Rent` may return a buffer larger than requested with unzeroed bytes from previous owners. Always slice to `wireLen` before sending.

---

## 4. Defend a UDP / Unreliable Loop Against Replays (`SeqWindow`)

```csharp
// Use one SeqWindow per connection (not internally synchronized).
var window = new SeqWindow(windowSize: 64, initial: 0, maxForwardJump: 2048);

void OnPacket(ushort seq, ReadOnlySpan<byte> payload)
{
    if (!window.TryAccept(seq, out bool outOfOrder))
    {
        // Reject: window.LastReject (Duplicate | Stale | TooFarAhead)
        LogReject(seq, window.LastRejectReason);
        return;
    }

    if (outOfOrder)
        ApplyLatePacket(seq, payload);
    else
        ApplyInOrderPacket(seq, payload);
}
```

Note that `initial` is purely diagnostic for `MaxAccepted` before the first packet arrives; the first accepted packet always establishes the baseline (`IsInitialized` flips from `false` to `true`).

---

## 5. Run Client/Server Clock Sync (`TimeSync`)

```csharp
var sync = new TimeSync(maxRttMs: 5_000);

// Client sends handshake request:
long sentAtMs = TimeSync.MonotonicNowMs();
ushort clientSent16 = SequenceMath.Ms16(sentAtMs);
SendHandshakeRequest(clientSent16);

// Server responds with its own SequenceMath.Ms16(serverNowMs).
// Client receives response:
long receivedAtMs = TimeSync.MonotonicNowMs();
if (sync.UpdateFromHandshake(serverTime16, clientSent16, sentAtMs, receivedAtMs))
{
    ushort estimatedServerNow16 = sync.ServerNow16;
    int offsetMs = sync.DeltaMs; // guaranteed in [-32768, +32767]
}
```

---

## 6. Frame Variable-Length Payloads Without Pre-Measuring (`Frame16`)

```csharp
Span<byte> buf = stackalloc byte[128];
var w = new PacketWriter(buf);
w.WriteByte(0x20); // outer opcode
var frame = w.BeginFrame16();
w.WriteVarInt32(-12);
w.WriteString16("hello");
w.EndFrame16(frame); // backfills exact payload byte count (8: 1-byte varint + 2-byte length + 5-byte UTF-8)
```

If `EndFrame16` receives `default(PacketWriter.Frame16)`, it throws `InvalidOperationException` instead of silently overwriting offset `0`.
