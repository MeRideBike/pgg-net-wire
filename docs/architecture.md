# Architecture

`PGG.Net.Wire` is a pure, zero-dependency binary framing library designed to sit at the bottom of a networking stack (UDP, WebSocket binary frames, TCP length-prefixed streams, or IPC pipes). It owns **wire encoding, bounds safety, replay math, compression guards, and clock-offset estimation** — never sockets, threads, DI containers, or gameplay state.

```mermaid
flowchart TD
    App["Game Server / Real-Time Client (sockets, auth, gameplay state)"]
    App --> Codec["IPacketCodec (domain packet modules)"]
    App --> Multi["MultiFrame (batching and two-pass slicing)"]
    App --> Comp["CompressedFrame (Brotli and zip-bomb cap)"]
    App --> Seq["SeqWindow (16-bit replay/reorder window)"]
    App --> Sync["TimeSync (16-bit RTT offset estimator)"]
    App --> Pool["PooledBuffer (MemoryPool.Shared rental)"]

    Codec --> PW["PacketWriter / PacketReader (ref struct over Span / ReadOnlySpan)"]
    Multi --> PW
    Comp --> PW
    PW --> ZZ["ZigZag (16/32/64 signed mapping)"]
    Seq --> SM["SequenceMath (wrap-safe mod-65536 math)"]
    Sync --> SM
```

## Design Principles

1. **Zero external dependencies:** `src/PGG.Net.Wire` relies exclusively on the .NET BCL (`net10.0` LTS primary target; `net8.0` included for legacy compatibility).
2. **Validate before mutating:** Capacity checks (`PacketWriter.Ensure`), varint length pre-checks, `MultiFrame` two-pass validation, and `CompressedFrame` compress-before-header prevent partial writes and partial callbacks on failure.
3. **No exception-driven parsing on untrusted input:** Every hot-path decoder exposes `Try*` returning `false` and rewinding cursor position on malformed, truncated, non-canonical, or invalid-UTF-8 input.
4. **No unbounded pre-allocation from wire headers:** `CompressedFrame.TryDecodeToArray` caps initial pooled scratch buffers at `64 KiB`, grows incrementally up to `maxDecompressedBytes`, clears pooled scratch arrays on return, and allocates the exact output array only after decompression succeeds.
5. **Stack-only hot paths & AOT compatibility:** `PacketWriter` and `PacketReader` are `ref struct` types; the assembly builds clean with `IsTrimmable=true` and `IsAotCompatible=true`.
6. **Explicit ownership & thread safety:** Stateless helpers (`ZigZag`, `SequenceMath`, `MultiFrame`, `CompressedFrame`, `PooledBuffer`) are thread-safe; `PacketWriter`/`PacketReader` are stack-local; `SeqWindow` is single-thread per connection; `TimeSync` supports concurrent reads of its offset/clock properties when using the default `MonotonicNowMs` clock (or a thread-safe caller-supplied `clockMs` callback).

## Architectural Decisions

See [`docs/adr/`](adr/README.md) for the recorded design decisions and tradeoffs.
