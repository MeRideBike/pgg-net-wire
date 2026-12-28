# Wire Format Specification

Every multi-byte value written by `PGG.Net.Wire` uses **little-endian** byte order. This reference specifies the exact byte layout so non-.NET clients (Rust, Go, C++, GDScript, TypeScript) can interoperate bit-for-bit.

---

## 1. Fixed Scalars

| Type | Size (bytes) | Layout / Rule |
|---|---:|---|
| `byte` / `u8` | 1 | Unsigned `0..255` |
| `sbyte` / `i8` | 1 | Two's complement `-128..127` |
| `bool` | 1 | Strictly `0x00` (`false`) or `0x01` (`true`). Readers reject `0x02..0xFF` and rewind. |
| `ushort` / `u16` | 2 | Little-endian |
| `short` / `i16` | 2 | Little-endian two's complement |
| `uint` / `u32` | 4 | Little-endian |
| `int` / `i32` | 4 | Little-endian two's complement |
| `ulong` / `u64` | 8 | Little-endian |
| `long` / `i64` | 8 | Little-endian two's complement |
| `float` / `f32` | 4 | Little-endian IEEE 754 binary32 (`BitConverter.SingleToInt32Bits`) |
| `double` / `f64` | 8 | Little-endian IEEE 754 binary64 (`BitConverter.DoubleToInt64Bits`) |

---

## 2. Canonical LEB128 Varints & ZigZag

### Unsigned (`VarUInt32` / `VarUInt64`)

```text
Byte 0..k-1: [1 | 7 payload bits]   (MSB = continuation bit)
Byte k:      [0 | 7 payload bits]   (least-significant 7-bit groups come first)
```

- `VarUInt32`: 1–5 bytes. On byte 5 (`shift == 28`), upper nibble `(b & 0xF0)` must be `0`.
- `VarUInt64`: 1–10 bytes. On byte 10 (`shift == 63`), `(b & 0xFE)` must be `0`.
- **Canonical requirement:** If `shift > 0` on the terminating byte, `b` must be non-zero (overlong encodings like `0x80 0x00` for `0` are rejected and rewound).

### Signed (`VarInt32` / `VarInt64` via ZigZag)

Signed integers map to unsigned before LEB128 encoding so small negative numbers occupy 1 byte:

| Signed | Unsigned (ZigZag) | Formula |
|---:|---:|---|
| `0` | `0` | `encode(n) = (n << 1) ^ (n >> (bits - 1))` (arithmetic sign-extending shift on signed `n`) |
| `-1` | `1` | `decode(u) = (u >> 1) ^ -(u & 1)` (logical zero-filling shift on unsigned `u`) |
| `1` | `2` | |
| `-2` | `3` | |
| `short.MinValue` (`-32768`) | `65535` | `ZigZag.Decode16` rejects `u > 65535` |

---

## 3. Length-Prefixed Slices & Strings

| Encoding | Prefix | Payload | Notes |
|---|---|---|---|
| `Bytes8` | `u8 len` | `len` raw bytes | `0..255` bytes |
| `Bytes16` | `u16 len` (LE) | `len` raw bytes | `0..65535` bytes |
| `Bytes32` | `u32 len` (LE) | `len` raw bytes | Reader rejects `len > int.MaxValue` (2,147,483,647) |
| `String16` | `u16 byteLen` (LE) | `byteLen` UTF-8 bytes | `null` writes as `0x0000` (empty string). Readers validate via `Utf8.IsValid`. |
| `String16OrNull` | `u16 byteLen` (LE) | `byteLen` UTF-8 bytes | `0xFFFF` = `null`; `0x0000` = `""`; max non-null payload = `65534` UTF-8 bytes. |

---

## 4. `Frame16` (Backfilled Length Prefix)

```text
[u16 payloadLen (LE)] [payload bytes (0..65535)]
```

`BeginFrame16()` reserves and zeroes 2 bytes; `EndFrame16(frame)` backfills `Position - (mark + 2)` with `checked((ushort)...)`.

---

## 5. `MultiFrame` (Batched Subframes)

```text
+----------+----------+---------------+----------+---------------+-----+
| u8 opCode| u16 len1 | subframe1 ... | u16 len2 | subframe2 ... | ... |
+----------+----------+---------------+----------+---------------+-----+
  default:   LE, 1..    raw bytes       LE, 1..    raw bytes
   0x7F      65535                      65535
```

- An empty batch is valid and occupies 1 byte: `[opCode]`.
- When `requireNonZeroFirstByte == true` (default), `subframe[0]` must be non-zero.
- Both `Decode` and `TryDecode` run a **full pre-validation pass** before invoking any caller callback, preventing partial side effects on truncated trailing subframes.

---

## 6. `CompressedFrame` (Brotli)

```text
+----------+----------------------+---------------------------+
| u8 opCode| u32 rawLength (LE)   | Brotli-compressed payload |
+----------+----------------------+---------------------------+
  default:   uncompressed size      0 bytes iff rawLength == 0
   0x7E
```

- Empty payload (`rawLength == 0`): exactly 5 bytes (`[opCode][0x00, 0x00, 0x00, 0x00]`). Any trailing byte is rejected.
- Non-empty payload: `maxDecompressedBytes >= 0` (default `1 MiB` = `1_048_576`), `rawLength <= maxDecompressedBytes` (and `<= Array.MaxLength` in `TryDecodeToArray`), `compressed.Length > 0`, `BrotliDecoder` must return `OperationStatus.Done`, consume **all** compressed bytes, and emit **exact** `rawLength` bytes.
- Quality must be in `0..11`, window in `10..24`. Failed `TryEncode` leaves the destination header untouched.

---

## 7. `SeqWindow` (16-bit Sliding Replay Window)

- Tracks sequence numbers modulo `65536` using half-range distance:

```text
d = (to - from) & 0xFFFF
forwardDiff = (d <= 0x7FFF) ? d : (d - 0x10000)
```

- `windowSize` is validated in `1..64` (64-bit `ulong` bitmask where bit `0` is `MaxAccepted` and bit `k` is `MaxAccepted - k`).
- `maxForwardJump` is validated in `1..32767` (default `2048`).
- First accepted packet after construction or `Reset()` sets `IsInitialized = true`, `MaxAccepted = seq`, and `bitmap = 1UL`.
- `forwardDiff == 0` → `Duplicate`; `forwardDiff > MaxForwardJump` → `TooFarAhead`; `-forwardDiff >= windowSize` → `Stale`; `-forwardDiff < windowSize` and bit already set → `Duplicate`.

---

## 8. `TimeSync` (16-bit RTT-Compensated Offset)

Client sends `clientTimeSent16 = Ms16(sentAtMs)`. Server replies with `serverTime16 = Ms16(serverNowMs)`. On receive at `receivedAtMs`:

```text
rtt     = (ulong)receivedAtMs - (ulong)sentAtMs     (reject if receivedAtMs < sentAtMs or rtt > maxRttMs)
delta   = (short)(serverTime16 - clientTimeSent16)
DeltaMs = (short)(delta - (int)(rtt / 2UL))         (strictly wrapped into [-32768, +32767])
```

- Exact when `|serverMs - clientMs| + rtt / 2 <= 32767 ms`; otherwise `ServerNow16` remains exact modulo `65536`.
- `maxRttMs` is validated in `0..65534` (`short.MaxValue * 2`).
