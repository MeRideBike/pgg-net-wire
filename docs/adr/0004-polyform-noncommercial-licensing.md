# ADR 0004: PolyForm Noncommercial 1.0.0 & GitHub Releases Distribution

- **Status:** Accepted
- **Date:** 2026-12-28

## Context
The library owner wants developers and hobbyists to freely use, inspect, modify, and share the library for noncommercial work, while requiring prior written approval for commercial exploitation. Distribution should avoid unnecessary external registry credential surfaces.

## Decision
- License under verbatim SPDX **PolyForm Noncommercial License 1.0.0** (`LICENSE` + `NOTICE` packed in `.nupkg` alongside `<PackageLicenseExpression>PolyForm-Noncommercial-1.0.0</PackageLicenseExpression>`).
- Contributions follow the Developer Certificate of Origin (DCO) under the repository license; commercial relicensing requires a separate signed agreement (no implicit commercial grant in PRs).
- Distribute `.nupkg`, `.snupkg`, `SHA256SUMS.txt`, and SLSA build provenance attestations exclusively via **GitHub Releases** (immutable `v*` tag ruleset).

## Consequences
- Clear noncommercial/commercial boundary; note GitHub's UI displays `Other` because PolyForm Noncommercial is outside GitHub's built-in preset.
- Zero nuget.org API keys stored in repository secrets; consumers install from a verified local feed after checking checksums/provenance.
