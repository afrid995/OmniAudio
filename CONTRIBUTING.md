# Contributing to OmniAudio

Thank you for your interest in OmniAudio. Please review [AGENTS.md](AGENTS.md) and [PROJECT_STATUS.md](PROJECT_STATUS.md) before making changes.

## Project Scope & Architectural Boundaries

- **Finalized Scope:** Driverless user-mode system-wide audio forwarding (plus optional single-process-tree capture) on Windows x64 (`C#/.NET 10 LTS`).
- **Out of Scope:** Virtual audio drivers, concurrent many-to-many per-application routing, direct-source silencing, cloud services, or unrelated audio features.
- **Native Audio Safety:** Keep COM interfaces in `src/NativeAudio.cs` with exact SDK ordering; create and release playback streams on their owning MTA thread; avoid allocations, locks, and logging in steady-state audio loops; never route the capture source back to itself.

## Local Build & Verification

Use the repository-local `.NET 10` SDK (`.tools/dotnet`, installed via `scripts/install-local-sdk.ps1` if needed):

```powershell
.\scripts\build.ps1
.\scripts\test.ps1
.\scripts\build-production.ps1
.\scripts\test.ps1 -Production
.\scripts\build-desktop.ps1
```

Before opening a pull request:
1. Ensure all offline regression suites (`test.ps1`, `test.ps1 -Production`, `OmniAudio.Desktop.exe --self-test`, and `--smoke-test`) pass.
2. Separate automated API/synthetic checks from physical hardware listening confirmation. Never fabricate hardware test results.
3. Keep `CHANGELOG.md`, `PROJECT_STATUS.md`, and relevant documentation synchronized with your changes.
