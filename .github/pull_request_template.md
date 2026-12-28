## Summary

<!-- Briefly describe what changed and why. -->

## Related Issue

<!-- e.g. Fixes #12 -->

## Checklist

- [ ] Keeps **zero external NuGet dependencies** in `src/PGG.Net.Wire` (BCL only)
- [ ] Preserves zero-allocation hot-path semantics (non-string `TryRead*`, `MultiFrame.TryEncode`/`TryDecode`, `CompressedFrame.TryDecode`, `SeqWindow`, `TimeSync`) and bounds-safe non-throwing parsing on untrusted input
- [ ] All public types and members have accurate XML doc comments (`CS1591` is an error)
- [ ] `dotnet format PGG.Net.Wire.sln --verify-no-changes` and `dotnet build PGG.Net.Wire.sln --configuration Release` pass with 0 warnings/errors
- [ ] `dotnet test PGG.Net.Wire.sln --no-build --configuration Release` passes across all target frameworks (`net10.0` and `net8.0`)
- [ ] `dotnet run --project samples/PGG.Net.Wire.Demo --no-build --configuration Release` runs cleanly
- [ ] `docs/` (`wire-format.md`, `recipes.md`, `architecture.md`, `adr/`) updated if wire format or public behavior changed
- [ ] `CHANGELOG.md` updated under `[Unreleased]` for user-visible changes
- [ ] **DCO / License:** I certify the origin of this contribution under the Developer Certificate of Origin and agree it is licensed under the repository's **PolyForm Noncommercial License 1.0.0** (commercial relicensing requires a separate signed agreement).
