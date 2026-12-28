# ADR 0001: Zero External NuGet Dependencies in Core Library

- **Status:** Accepted
- **Date:** 2026-12-28

## Context
Binary framing libraries sit at the lowest layer of real-time servers and clients. Any transitive NuGet dependency expands vulnerability/supply-chain exposure (for example, `MessagePack` advisories observed in the originating game server), complicates NativeAOT/trimming, and creates diamond-dependency conflicts for consumers.

## Decision
`src/PGG.Net.Wire` depends exclusively on the .NET BCL (`Span<byte>`, `BinaryPrimitives`, `MemoryPool<byte>`, `BrotliEncoder`/`BrotliDecoder`, `System.Text.Unicode.Utf8`). CI and Release workflows assert zero `<dependency ` elements exist in the packed `.nuspec`.

## Consequences
- Minimal attack surface, zero version conflicts, instant restore, and full `IsTrimmable` + `IsAotCompatible` compliance.
- Higher-level serialization (JSON, MessagePack, Protobuf) remains out of scope for this package.
