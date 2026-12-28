# Changelog

All notable changes to **PGG.Net.Wire** are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- Golden-standard repository governance (`CONTRIBUTING.md`, `SECURITY.md`, `CODE_OF_CONDUCT.md`), GitHub issue/PR templates, Dependabot configuration, tag-triggered release workflow (`.nupkg` + `.snupkg` + `SHA256SUMS.txt`), and declarative `main` branch ruleset definition.
- NuGet metadata (`PackageProjectUrl`, `RepositoryUrl`, `PublishRepositoryUrl`, `EmbedUntrackedSources`, `.snupkg` symbol packages, `ContinuousIntegrationBuild`).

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
- Licensed under PolyForm Noncommercial License 1.0.0.
