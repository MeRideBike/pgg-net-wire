# Security Policy

## Supported Versions

| Version | Supported |
|---|---|
| `0.2.x` | Yes |
| `0.1.x` | Upgrade to `0.2.x` (adds strict LEB128/UTF-8/bool validation, `TimeSync` overflow fix, and `.NET 10 LTS` target) |

## Reporting a Vulnerability

**Please do not report security vulnerabilities through public GitHub issues.**

Use **GitHub Private Vulnerability Reporting** to submit a confidential report:
<https://github.com/MeRideBike/pgg-net-wire/security/advisories/new>

Include, if possible:
- Affected version and commit SHA
- Minimal reproduction bytes or unit test
- Expected vs. actual behavior (e.g., buffer overrun, unbounded allocation, DoS loop, panic/exception on untrusted input, replay bypass)

## Scope

In-scope reports for `PGG.Net.Wire` include:
- Out-of-bounds reads/writes or integer overflow in `PacketReader` / `PacketWriter` / `MultiFrame`
- Zip-bomb, LOH pre-allocation DoS, or pooled-buffer residue leaks in `CompressedFrame`
- Replay, duplicate, or wrap-around acceptance bypasses in `SeqWindow`
- Unhandled exceptions or non-canonical/invalid-UTF-8 acceptance in `Try*` APIs
- Build/release workflow supply-chain vulnerabilities

## Response Targets

- **Initial acknowledgment:** within 5 business days
- **Triage & fix timeline:** prioritized based on severity; patched releases published via GitHub Releases with updated `SHA256SUMS.txt` and SLSA build provenance attestations.
