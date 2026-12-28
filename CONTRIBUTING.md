# Contributing to PGG.Net.Wire

Thank you for your interest in contributing!

## Guiding Principles

- **Zero external dependencies:** `src/PGG.Net.Wire` targets the .NET BCL only (`net10.0;net8.0`). Do not add third-party NuGet dependencies to the core library.
- **No exception-driven parsing on untrusted input:** Prefer `TryRead*` / `TryDecode` returning `false` cleanly with position rewound on malformed input.
- **No partial writes / no unbounded allocations:** Validate lengths and buffer bounds *before* mutating caller buffers or allocating arrays from wire headers.
- **Strict cleanliness:** `TreatWarningsAsErrors`, `EnableNETAnalyzers` (`latest-recommended`), and `EnforceCodeStyleInBuild` are enforced across the solution; `IsTrimmable`, `IsAotCompatible`, `EnablePackageValidation`, and `CS1591` XML documentation checks are enforced on `src/PGG.Net.Wire`.

## Workflow

1. Fork the repository and create a branch from `main` (e.g., `fix/seqwindow-edge` or `feat/span-helper`).
2. Keep pull requests small and focused on one logical change.
3. Add or update unit tests in `tests/PGG.Net.Wire.Tests/` covering boundary, error, and allocation behavior.
4. Run the full verification sequence locally (requires .NET 10 SDK and .NET 8 runtime):
   ```bash
   dotnet restore PGG.Net.Wire.sln
   dotnet format PGG.Net.Wire.sln --verify-no-changes --no-restore
   dotnet build PGG.Net.Wire.sln --no-restore --configuration Release
   dotnet test PGG.Net.Wire.sln --no-build --configuration Release
   dotnet run --project samples/PGG.Net.Wire.Demo --no-build --configuration Release
   dotnet pack src/PGG.Net.Wire/PGG.Net.Wire.csproj --no-build --configuration Release --output ./artifacts
   ```
5. Use [Conventional Commits](https://www.conventionalcommits.org/) (`feat:`, `fix:`, `docs:`, `test:`, `refactor:`, `chore:`) and update `CHANGELOG.md` under `[Unreleased]` for user-visible changes.

## Licensing & DCO

This project is licensed under the **PolyForm Noncommercial License 1.0.0** (see `LICENSE` and `NOTICE`).

By opening a pull request, you certify under the [Developer Certificate of Origin (DCO)](https://developercertificate.org/) that you have the right to submit the contribution and agree that it is contributed under the **PolyForm Noncommercial License 1.0.0** (`SPDX: PolyForm-Noncommercial-1.0.0`). Any separate commercial relicensing requires an explicit signed written agreement with the contributor — no implicit commercial grant is assumed from opening a pull request.

For questions or commercial licensing inquiries, contact `ethanbianchi@gmail.com`.
