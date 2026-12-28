# ADR 0003: Incremental Pooled Brotli Decoding for Zip-Bomb Defense

- **Status:** Accepted
- **Date:** 2026-12-28

## Context
A naive `new byte[declaredLen]` decoder allows a 5-byte forged frame declaring `1 MiB` (or more) to force immediate Large Object Heap (LOH) allocation before Brotli decoding even inspects byte 0, enabling trivial memory-exhaustion DoS. Leaving pooled scratch arrays unzeroed also risks leaking fragments across unrelated requests.

## Decision
- Enforce `rawLength <= maxDecompressedBytes` (default `1 MiB`) and require exact consumed/written byte counts (`OperationStatus.Done`).
- In `CompressedFrame.TryDecodeToArray`, start pooled `ArrayPool<byte>.Shared` scratch buffers at most `64 KiB` (off LOH), double incrementally only as real output expands, return scratch arrays with `clearArray: true`, and allocate the exact `byte[]` only after decompression finishes and matches `rawLength`.

## Consequences
- Forged-header frames fail immediately without allocating the claimed output buffer or touching LOH.
- Small extra CPU cost for zeroing scratch buffers on return, outweighed by cross-tenant confidentiality guarantees.
