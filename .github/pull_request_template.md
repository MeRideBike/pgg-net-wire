## Summary

<!-- Briefly describe what changed and why. -->

## Related Issue

<!-- e.g. Fixes #12 -->

## Checklist

- [ ] Keeps **zero external NuGet dependencies** in `src/PGG.Net.Wire` (pure .NET 8 BCL)
- [ ] Preserves zero-allocation / bounds-safe / non-throwing `Try*` semantics on untrusted input
- [ ] `dotnet build PGG.Net.Wire.sln --configuration Release --warnaserror` passes with 0 warnings
- [ ] `dotnet test PGG.Net.Wire.sln --no-build --configuration Release` passes (new tests cover boundary/error cases)
- [ ] `CHANGELOG.md` updated under `[Unreleased]` for user-visible changes
- [ ] Public API changes documented clearly in XML doc comments / `README.md`
- [ ] Contribution is compatible with the repository's PolyForm Noncommercial 1.0.0 license
