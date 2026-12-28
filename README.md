# PGG.Net.Wire

[![CI](https://github.com/MeRideBike/pgg-net-wire/actions/workflows/ci.yml/badge.svg)](https://github.com/MeRideBike/pgg-net-wire/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/MeRideBike/pgg-net-wire?include_prereleases&label=release)](https://github.com/MeRideBike/pgg-net-wire/releases)
[![.NET 8.0](https://img.shields.io/badge/.NET-8.0-512BD4)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
[![Dependencies: 0](https://img.shields.io/badge/dependencies-0-brightgreen)](#features)
[![License: PolyForm Noncommercial 1.0.0](https://img.shields.io/badge/License-PolyForm%20Noncommercial%201.0.0-orange)](https://polyformproject.org/licenses/noncommercial/1.0.0)

Zero-allocation binary protocol framing primitives for real-time .NET applications and multiplayer games.

**Zero external NuGet dependencies.** Pure .NET 8 BCL (`Span<byte>`, `BinaryPrimitives`, `MemoryPool<byte>`, `BrotliEncoder`/`BrotliDecoder`).

## Features

| Type | Purpose |
|---|---|
| `PacketWriter` | Zero-alloc `ref struct` little-endian span writer: fixed scalars, LEB128 varints, ZigZag signed varints, length-prefixed bytes, UTF-8 `String16`/`String16OrNull` (`0xFFFF` sentinel), zeroing `Reserve`/`Skip`, power-of-two `Align`, and sentinel-guarded `BeginFrame16`/`EndFrame16` length backfill. |
| `PacketReader` | Zero-alloc `ref struct` reader with both throwing `Read*` methods (rewind-on-failure) and non-throwing `TryRead*` methods (no exception-driven decoding on untrusted input) plus LEB128 overflow guards. |
| `ZigZag` | Signed-to-unsigned ZigZag helpers for 16-, 32-, and 64-bit integers. |
| `MultiFrame` | Batch framing (`[u8 opCode][ [u16 len][subframe] ... ]`) with two-pass pre-validation and zero-alloc `TryDecode` span slicing. |
| `CompressedFrame` | Brotli frame wrapper (`[u8 opCode][u32 rawLenLE][brotli bytes]`) with strict `maxDecompressedBytes` zip-bomb protection and incremental `ArrayPool` decoding (prevents forged-header LOH allocation DoS). |
| `SeqWindow` | Wrap-safe 16-bit sliding replay/reorder window (`windowSize` 1–64, configurable `maxForwardJump`, full 64-slot bitmap shift safety, explicit first-packet initialization). |
| `SequenceMath` | Wrap-safe 16-bit modular timestamp/sequence difference helpers (`Ms16`, `ShortDiff16`, `ForwardDiff16`). |
| `TimeSync` | Compact 16-bit RTT-compensated clock-offset estimator with monotonic default clock, overflow-safe RTT outlier rejection, and documented ±32.767 s horizon. |
| `PooledBuffer` | Thin `MemoryPool<byte>.Shared.Rent` helper for pooled encoding buffers. |
| `IPacketCodec<T>` | Optional strongly typed, non-boxing codec interface for domain packet modules. |

## Quick Start

```csharp
using PGG.Net.Wire;

Span<byte> buf = stackalloc byte[128];
var writer = new PacketWriter(buf);
writer.WriteByte(0x10);
writer.WriteVarInt32(-42);
writer.WriteString16("hello");

var reader = new PacketReader(writer.WrittenSpan);
if (reader.TryReadByte(out var op) &&
    reader.TryReadVarInt32(out var delta) &&
    reader.TryReadString16(out var text))
{
    // op == 0x10, delta == -42, text == "hello"
}
```

### Sliding Sequence Window (Replay & Reorder Protection)

```csharp
var window = new SeqWindow(windowSize: 64, initial: 0, maxForwardJump: 2048);
if (window.TryAccept(seq, out bool outOfOrder))
{
    // accepted (outOfOrder == true if behind max inside window)
}
else
{
    // rejected: window.LastReject (Duplicate | Stale | TooFarAhead)
}
```

### Zero-Alloc Multi-Frame Batching

```csharp
int written = MultiFrame.Encode(buf, new[] { frame1, frame2 });
bool ok = MultiFrame.TryDecode(buf.Slice(0, written), subframe =>
{
    // Handle each subframe span without heap allocation
});
```

## Build, Test & Pack

```bash
dotnet restore PGG.Net.Wire.sln
dotnet build PGG.Net.Wire.sln --configuration Release --warnaserror
dotnet test PGG.Net.Wire.sln --no-build --configuration Release
dotnet pack src/PGG.Net.Wire/PGG.Net.Wire.csproj --no-build --configuration Release --warnaserror --output ./artifacts
```

## Security & Contributing

- **Security vulnerabilities:** Report privately via [GitHub Private Vulnerability Reporting](https://github.com/MeRideBike/pgg-net-wire/security/advisories/new) — see `SECURITY.md`.
- **Contributing:** PRs and bug reports are welcome — see `CONTRIBUTING.md` and `CODE_OF_CONDUCT.md`.
- **Changelog:** See `CHANGELOG.md`.

## License

Licensed under the **PolyForm Noncommercial License 1.0.0** (`SPDX: PolyForm-Noncommercial-1.0.0`):
https://polyformproject.org/licenses/noncommercial/1.0.0

See the `LICENSE` and `NOTICE` files included in the repository root and NuGet package.

You may use, modify, and share this software for **noncommercial purposes**. Commercial use requires prior written approval from the copyright holder (`ethanbianchi@gmail.com`).
