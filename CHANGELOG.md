# Changelog

All notable changes to **PGG.Net.Wire** are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- `docs/wire-format.md` (bit-for-bit wire layout spec for cross-language clients), `docs/recipes.md` (end-to-end usage patterns), `docs/architecture.md` (component diagram and principles), and `docs/adr/` (ADRs `0001`–`0004`).
- Runnable console demo at `samples/PGG.Net.Wire.Demo/` (included in `PGG.Net.Wire.sln`, excluded from NuGet packing, executed in CI on Ubuntu and Windows).
- Interactive Blazor WebAssembly Packet Playground at `samples/PGG.Net.Wire.Playground/` deployed to GitHub Pages via `.github/workflows/pages.yml` (runs the real compiled `PGG.Net.Wire` library in-browser).
- `README.md` quick-navigation links, project structure tree, demo instructions, and `SLSA Provenance` badge referencing GitHub Releases attestations.
- Hardened `.github/ruleset-main.json` to require `Analyze (actions)` and `Analyze (csharp)` CodeQL checks (shipped in PR #7).

## [0.2.0] - 2026-12-28

### Added
- Multi-targeting for **`net10.0` (LTS)** alongside legacy **`net8.0`** compatibility.
- Complete XML documentation comments across all public types and members (removed `CS1591` suppression).
- Compiler/analyzer/supply-chain enforcement in `Directory.Build.props`, `Directory.Packages.props`, `nuget.config`, `global.json`, `.gitattributes`, and `.github/CODEOWNERS`: `TreatWarningsAsErrors`, `EnableNETAnalyzers` (`latest-recommended`), `EnforceCodeStyleInBuild`, `IsTrimmable`, `IsAotCompatible`, `EnablePackageValidation`, and strict `NuGetAudit`.
- `PacketReader.TryReadBytes8`, `TryReadBytes32`, `TryPeekByte`, and `TrySkip`.
- `MultiFrame.TryEncode` overloads (`ReadOnlyMemory<byte>[]` and `ReadOnlySpan<ReadOnlyMemory<byte>>`).
- `SeqWindow.MinWindowSize`, `SeqWindow.MaxWindowSize`, and `TimeSync.MaxAllowedRttMs` constants.
- `coverlet.collector` code coverage, TRX test report artifacts, and zero-allocation regression tests (`GC.GetAllocatedBytesForCurrentThread()`) plus `IPacketCodec<TMessage>` test coverage.
- SHA-pinned GitHub Actions (Node 24-ready majors), `.github/workflows/codeql.yml` (`actions` + `csharp`), `.github/ruleset-tags.json` (immutable `v*` tags), `main`-ancestry/SemVer/`CHANGELOG` release gates, Windows + Ubuntu release verification, and SLSA build provenance (`actions/attest-build-provenance`).

### Changed
- **Breaking (strictness & contract fixes):**
  - `PacketReader.ReadBool`/`TryReadBool` now accept only `0` or `1` (reject other bytes and rewind position).
  - `PacketReader.ReadVarUInt32`/`TryReadVarUInt32` and `ReadVarUInt64`/`TryReadVarUInt64` now reject non-canonical/overlong LEB128 encodings (e.g. `0x80 0x00`).
  - `PacketReader.ReadString16*`/`TryReadString16*` now strictly validate UTF-8 via `System.Text.Unicode.Utf8.IsValid` (no silent `U+FFFD` replacement).
  - `PacketWriter.Ensure` and `MultiFrame.Encode` throw `InvalidOperationException` instead of runtime-reserved `IndexOutOfRangeException` (`CA2201`).
  - `PacketReader.Need` throws `EndOfStreamException` instead of `IndexOutOfRangeException` (`CA2201`); negative counts in `PacketWriter`/`PacketReader` throw `ArgumentOutOfRangeException`.
  - `SeqWindow` constructor throws `ArgumentOutOfRangeException` when `windowSize` is outside `1..64` instead of silently clamping.
  - `MultiFrame.TryDecode` throws `ArgumentNullException` when `onSubframe` is `null` instead of returning `false`.
  - `ZigZag.Decode16` throws `ArgumentOutOfRangeException` when `value > 65535`.
  - `CompressedFrame.TryEncode`/`TryDecode` throw `ArgumentException` when source and destination spans overlap.
- Aligned `CONTRIBUTING.md` and PR template around DCO + PolyForm Noncommercial 1.0.0 (removed implicit commercial-relicensing language) and clarified `CODE_OF_CONDUCT.md` private contact email.

### Fixed
- `TimeSync.DeltaMs` now wraps modulo 65536 into `[-32768, +32767]` (previously could drift outside range, e.g., `-47,768` at default `maxRttMs`), constructor caps `maxRttMs <= 65534`, and `MonotonicNowMs()` uses exact `Int128` arithmetic instead of `double` (eliminates long-uptime precision drift).
- `CompressedFrame.TryDecodeToArray` caps initial pooled scratch allocation at `64 KiB` and clears pooled arrays on return (`clearArray: true`).
- `CHANGELOG.md` and `README.md` corrected to match actual repository state, API signatures, and GitHub Releases distribution.

## [0.1.0] - 2026-12-28

### Added
- Initial standalone extraction with zero external NuGet dependencies (`net8.0` BCL only).
- `PacketWriter` and `PacketReader` (`ref struct` little-endian span IO, LEB128/ZigZag varints, non-throwing `TryRead*`, rewind-on-failure throwing readers, overflow-safe `Ensure`, zeroing `Reserve`/`Skip`, sentinel-guarded `Frame16`, power-of-two `Align`, `String16`/`String16OrNull`).
- `ZigZag`, `PooledBuffer`, `SequenceMath`, and `IPacketCodec<TMessage>`.
- `MultiFrame` batch framing with two-pass pre-validation and zero-alloc `TryDecode` span slicing.
- `CompressedFrame` Brotli wrapper with strict `maxDecompressedBytes` zip-bomb guard, incremental `ArrayPool` decoding (eliminating forged-header LOH allocation DoS), and upfront `quality`/`window` validation.
- `SeqWindow` wrap-safe 16-bit sliding replay/reorder window (`windowSize` 1–64 with 64-bit shift-mask safety, explicit first-packet initialization, configurable `maxForwardJump`, and `SeqRejectReason`).
- `TimeSync` compact 16-bit RTT-compensated clock-offset estimator with monotonic default clock and overflow-safe RTT outlier rejection.
- 62 unit tests covering wire round-trips, boundaries, overflow/fuzz negatives, zip-bomb defense, and wrap-around sequence behavior.
- Governance & GitHub automation included in `v0.1.0` commit `d2cf11a`: `CONTRIBUTING.md`, `SECURITY.md`, `CODE_OF_CONDUCT.md`, issue/PR templates, Dependabot configuration, CI/release workflows, `ruleset-main.json`, and NuGet SourceLink/symbol metadata.
- Licensed under PolyForm Noncommercial License 1.0.0.
