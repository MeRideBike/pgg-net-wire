# ADR 0002: Canonical LEB128, Strict Booleans, and Strict UTF-8

- **Status:** Accepted
- **Date:** 2026-12-28

## Context
Lenient binary parsers allow parser differentials and smuggling:
- Overlong LEB128 (`0x80 0x00` decoding to `0`) lets identical logical values produce distinct byte sequences.
- Treating any non-zero byte (`0x02..0xFF`) as `true` masks wire corruption or forged flags.
- `Encoding.UTF8.GetString` silently replaces invalid byte sequences with `U+FFFD` rather than rejecting malformed input.

## Decision
In `v0.2.0`:
- `PacketReader` rejects non-canonical/overlong LEB128 (`b == 0 && shift > 0`).
- `ReadBool`/`TryReadBool` accept only `0x00` or `0x01`.
- `ReadString16*`/`TryReadString16*` validate payloads using zero-alloc `System.Text.Unicode.Utf8.IsValid` before decoding.
- All `Try*` failures rewind cursor position cleanly without throwing.

## Consequences
- Eliminates silent coercion and parser differentials on untrusted network input.
- Breaking change from `v0.1.0` for any non-conformant sender; documented in `CHANGELOG.md`.
