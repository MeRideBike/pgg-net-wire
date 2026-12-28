# PGG.Net.Wire

[![CI](https://github.com/MeRideBike/pgg-net-wire/actions/workflows/ci.yml/badge.svg)](https://github.com/MeRideBike/pgg-net-wire/actions/workflows/ci.yml)
[![CodeQL](https://github.com/MeRideBike/pgg-net-wire/actions/workflows/codeql.yml/badge.svg)](https://github.com/MeRideBike/pgg-net-wire/actions/workflows/codeql.yml)
[![Release](https://img.shields.io/github/v/release/MeRideBike/pgg-net-wire?include_prereleases&label=release)](https://github.com/MeRideBike/pgg-net-wire/releases)
[![Live Playground](https://img.shields.io/badge/demo-Blazor%20WASM%20Playground-512BD4)](https://meridebike.github.io/pgg-net-wire/)
[![SLSA Provenance](https://img.shields.io/badge/provenance-SLSA%20attested-blue)](https://github.com/MeRideBike/pgg-net-wire/releases)
[![.NET 10 LTS | .NET 8](https://img.shields.io/badge/.NET-10%20LTS%20%7C%208%20(legacy)-512BD4)](https://dotnet.microsoft.com/en-us/download/dotnet)
[![NativeAOT & Trimmable](https://img.shields.io/badge/AOT%20%26%20Trim-Compatible-brightgreen)](#build-test--pack)
[![Dependencies: 0](https://img.shields.io/badge/dependencies-0-brightgreen)](#features)
[![License: PolyForm Noncommercial 1.0.0](https://img.shields.io/badge/License-PolyForm%20Noncommercial%201.0.0-orange)](https://polyformproject.org/licenses/noncommercial/1.0.0)

Binary protocol framing primitives for real-time .NET applications and multiplayer games, designed for zero-allocation hot paths.

[Interactive Playground](https://meridebike.github.io/pgg-net-wire/) · [CLI Demo](#runnable-demo) · [Wire Format](https://github.com/MeRideBike/pgg-net-wire/blob/main/docs/wire-format.md) · [Recipes](https://github.com/MeRideBike/pgg-net-wire/blob/main/docs/recipes.md) · [Architecture](https://github.com/MeRideBike/pgg-net-wire/blob/main/docs/architecture.md) · [ADRs](https://github.com/MeRideBike/pgg-net-wire/blob/main/docs/adr/README.md) · [Security](https://github.com/MeRideBike/pgg-net-wire/blob/main/SECURITY.md)

**Zero external NuGet dependencies.** Pure .NET BCL (`net10.0` LTS primary target; `net8.0` included for legacy compatibility — note that Microsoft ended `.NET 8` support on **November 10, 2026**, so new projects should target `.NET 10` LTS).

## Installation

Packages are distributed via **[GitHub Releases](https://github.com/MeRideBike/pgg-net-wire/releases)** (not published to `nuget.org`). Each release includes `PGG.Net.Wire.<version>.nupkg`, `PGG.Net.Wire.<version>.snupkg`, `SHA256SUMS.txt`, and SLSA build provenance attestations.

Verify checksums (and optionally provenance via `gh attestation verify`), place the `.nupkg` in a local NuGet feed folder (e.g. `./packages`), and install:

```bash
dotnet add package PGG.Net.Wire --source ./packages --version 0.2.0
```

## Features

| Type | Purpose | Allocations | Thread Safety |
|---|---|---|---|
| `PacketWriter` | Little-endian `Span<byte>` writer: fixed scalars, canonical LEB128 varints, ZigZag signed varints, length-prefixed bytes (`Bytes8`/`16`/`32`), UTF-8 `String16`/`String16OrNull` (`0xFFFF` sentinel), zeroing `Reserve`/`Skip`, power-of-two `Align`, sentinel-guarded `Frame16` backfill. | Zero | Not thread-safe (`ref struct`) |
| `PacketReader` | Little-endian `ReadOnlySpan<byte>` reader with throwing `Read*` and non-throwing `TryRead*` APIs, canonical LEB128 checks, strict `0`/`1` booleans, strict UTF-8 validation (`Utf8.IsValid`), `TryPeekByte`/`TrySkip`, and rewind-on-failure. | Zero (except `ReadString*` / `TryReadString*` allocate non-empty `string`) | Not thread-safe (`ref struct`) |
| `ZigZag` | Signed-to-unsigned ZigZag helpers for 16-, 32-, and 64-bit integers (`Decode16` rejects values `> 65535`). | Zero | Stateless / thread-safe |
| `MultiFrame` | Batch framing (`[u8 opCode][ [u16 len][subframe] ... ]`) with two-pass pre-validation, `TryEncode`/`Encode`, and span-slicing `TryDecode`. | Zero (`TryEncode`/`TryDecode`); `Decode` allocates one `byte[]` per subframe | Stateless / thread-safe |
| `CompressedFrame` | Brotli frame wrapper (`[u8 opCode][u32 rawLenLE][brotli bytes]`) with strict `maxDecompressedBytes` zip-bomb protection, overlap checks, and pooled incremental decoding (64 KiB initial cap, cleared on return). | Zero managed buffer (`TryDecode`); `TryDecodeToArray` allocates exact output array after decompression | Stateless / thread-safe |
| `SeqWindow` | Wrap-safe 16-bit sliding replay/reorder window (`windowSize` 1–64 validated, configurable `maxForwardJump`, full 64-slot bitmap shift safety, explicit first-packet initialization). | Zero after construction | Single-thread / synchronize externally |
| `SequenceMath` | Wrap-safe 16-bit modular timestamp/sequence difference helpers (`Ms16`, `ShortDiff16(a, b) = a - b`, `ForwardDiff16(from, to) = to - from`). | Zero | Stateless / thread-safe |
| `TimeSync` | Compact 16-bit RTT-compensated clock-offset estimator with exact `Int128` monotonic default clock, overflow-safe `ulong` RTT rejection (`maxRttMs` capped at `65534`), and `DeltaMs` strictly wrapped to `[-32768, +32767]`. | Zero after construction | Concurrent reads safe |
| `PooledBuffer` | Thin `MemoryPool<byte>.Shared.Rent` helper (buffers may exceed requested length and contain stale bytes). | Pooled | Thread-safe |
| `IPacketCodec<T>` | Optional strongly typed, non-boxing codec interface for domain packet modules. | Implementation-defined | Implementation-defined |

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
// Note: `initial` is only a diagnostic value for MaxAccepted before the first packet arrives;
// the first accepted packet always initializes the replay window baseline.
var window = new SeqWindow(windowSize: 64, initial: 0, maxForwardJump: 2048);
if (window.TryAccept(seq, out bool outOfOrder))
{
    // accepted (outOfOrder == true if behind MaxAccepted inside window)
}
else
{
    // rejected: window.LastReject (Duplicate | Stale | TooFarAhead)
}
```

### Zero-Alloc Multi-Frame Batching

```csharp
ReadOnlyMemory<byte> frame1 = new byte[] { 0x10, 1, 2, 3 };
ReadOnlyMemory<byte> frame2 = new byte[] { 0x20, 9 };
Span<byte> buf = stackalloc byte[64];

if (MultiFrame.TryEncode(buf, [frame1, frame2], out int written))
{
    bool ok = MultiFrame.TryDecode(buf.Slice(0, written), subframe =>
    {
        // Handle each subframe span without heap allocation
    });
}
```

## Wire Format Guarantees

- **Byte order:** Little-endian for all multi-byte integers, floats, and length prefixes.
- **Floats:** IEEE 754 bit patterns (`SingleToInt32Bits` / `DoubleToInt64Bits`).
- **Varints:** Canonical minimal unsigned LEB128 (`0x80 0x00` and overflow encodings are rejected). Signed varints use ZigZag mapping first.
- **Booleans:** Strictly `0` (`false`) or `1` (`true`); other byte values are rejected.
- **Strings:** UTF-8 prefixed with `u16` byte length, strictly validated with `System.Text.Unicode.Utf8.IsValid`. `String16OrNull` reserves `0xFFFF` for `null`.

## Runnable Demo

- **Interactive Browser Playground (Blazor WebAssembly):** Open **[meridebike.github.io/pgg-net-wire](https://meridebike.github.io/pgg-net-wire/)** — runs the real compiled `PGG.Net.Wire` library locally in your browser (zero duplicated JS logic, zero tracking) with tabs for `VarInt`/`ZigZag`, `IPacketCodec<PlayerMove>`, `MultiFrame`, `CompressedFrame` (header/empty-frame/zip-bomb guards live in-browser; native Brotli round-trip requires desktop/server .NET in the CLI demo below because `.NET browser-wasm` omits native `libbrotli`), `SeqWindow`, and `TimeSync`. Run locally with:
  ```bash
  dotnet run --project samples/PGG.Net.Wire.Playground
  ```
- **Console Demo (`samples/PGG.Net.Wire.Demo`):** Prints hex dumps, `MultiFrame` batching, Brotli compression + zip-bomb rejection, `SeqWindow` wrap-around replay filtering, `TimeSync` half-RTT math, and asserts `0 bytes` allocated:
  ```bash
  dotnet run --project samples/PGG.Net.Wire.Demo --configuration Release
  ```

## Project Structure

```text
pgg-net-wire/
├── src/PGG.Net.Wire/                    # Zero-dependency net10.0 + net8.0 library
├── tests/PGG.Net.Wire.Tests/            # xUnit suite (66 tests per TFM + coverage + 0-alloc proofs)
├── samples/
│   ├── PGG.Net.Wire.Demo/               # Runnable CLI walkthrough (executed in CI)
│   └── PGG.Net.Wire.Playground/         # Blazor WASM interactive playground (GitHub Pages)
├── docs/
│   ├── wire-format.md                   # Bit-for-bit byte layout for cross-language clients
│   ├── recipes.md                       # End-to-end usage patterns
│   ├── architecture.md                  # Component diagram and design principles
│   └── adr/                             # Architecture Decision Records (0001–0004)
└── .github/                             # SHA-pinned CI, CodeQL, Pages, Release (SLSA), rulesets
```

## Build, Test & Pack

Requires the .NET 10 SDK (pinned via `global.json`) and .NET 8 runtime (for running `net8.0` tests):

```bash
dotnet restore PGG.Net.Wire.sln
dotnet format PGG.Net.Wire.sln --verify-no-changes --no-restore
dotnet build PGG.Net.Wire.sln --no-restore --configuration Release
dotnet test PGG.Net.Wire.sln --no-build --configuration Release --collect:"XPlat Code Coverage"
dotnet run --project samples/PGG.Net.Wire.Demo --no-build --configuration Release
dotnet pack src/PGG.Net.Wire/PGG.Net.Wire.csproj --no-build --configuration Release --output ./artifacts
```

## Security & Contributing

- **Security vulnerabilities:** Report privately via [GitHub Private Vulnerability Reporting](https://github.com/MeRideBike/pgg-net-wire/security/advisories/new) — see `SECURITY.md`.
- **Contributing:** PRs and bug reports are welcome — see `CONTRIBUTING.md` (DCO + PolyForm Noncommercial 1.0.0) and `CODE_OF_CONDUCT.md`.
- **Changelog:** See `CHANGELOG.md`.

## License

Licensed under the **PolyForm Noncommercial License 1.0.0** (`SPDX: PolyForm-Noncommercial-1.0.0`):
https://polyformproject.org/licenses/noncommercial/1.0.0

See the `LICENSE` and `NOTICE` files included in the repository root and NuGet package.

You may use, modify, and share this software for **noncommercial purposes**. Commercial use requires prior written approval from the copyright holder (`ethanbianchi@gmail.com`).
