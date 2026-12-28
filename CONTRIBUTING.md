# Contributing to PGG.Net.Wire

Thank you for your interest in contributing!

## Guiding Principles

- **Zero external dependencies:** `src/PGG.Net.Wire` targets the .NET 8 BCL only. Do not add third-party NuGet dependencies to the core library.
- **No exception-driven parsing on untrusted input:** Prefer `TryRead*` / `TryDecode` returning `false` cleanly with position rewound on malformed input.
- **No partial writes / no unbounded allocations:** Validate lengths and buffer bounds *before* mutating caller buffers or allocating arrays from wire headers.
- **Strict cleanliness:** All builds and packs must pass with `--warnaserror`.

## Workflow

1. Fork the repository and create a branch from `main` (e.g., `fix/seqwindow-edge` or `feat/span-helper`).
2. Keep pull requests small and focused on one logical change.
3. Add or update unit tests in `tests/PGG.Net.Wire.Tests/` covering edge cases and failure modes.
4. Run the full verification sequence locally:
   ```bash
   dotnet restore PGG.Net.Wire.sln
   dotnet build PGG.Net.Wire.sln --no-restore --configuration Release --warnaserror
   dotnet test PGG.Net.Wire.sln --no-build --configuration Release
   dotnet pack src/PGG.Net.Wire/PGG.Net.Wire.csproj --no-build --configuration Release --warnaserror
   ```
5. Use [Conventional Commits](https://www.conventionalcommits.org/) (`feat:`, `fix:`, `docs:`, `test:`, `refactor:`, `chore:`) and update `CHANGELOG.md` under `[Unreleased]` for user-visible changes.

## Licensing of Contributions

This project is licensed under the **PolyForm Noncommercial License 1.0.0** (see `LICENSE` and `NOTICE`).
By submitting a pull request, you confirm that you have the right to contribute the work and agree that your contribution may be distributed under the project's license and any separate commercial license granted by the copyright holder.

For questions or commercial licensing inquiries, email `ethanbianchi@gmail.com`.
