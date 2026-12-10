# Changelog

## v0.5.1 — Maintenance Patch (2026-12-10, Unsigned Validation Build)
- **Checksum Parser & Standard `SHA256SUMS.txt` Compatibility:** Included the `UpdateChecker` `Format-List` (`Algorithm / Hash / Path`) parsing fix in packaged binaries and standardized `SHA256SUMS.txt` output to `<sha256>  <filename>` ASCII format so both `v0.5.0` and `v0.5.1` clients verify updates cleanly.

## v0.5.0 — Distribution & Community (2026-12-09, Unsigned Validation Build)
- **GitHub Actions CI/CD (`.github/workflows/`):** Automated `windows-latest` CI workflow (`ci.yml`) running offline `.NET Framework 4.x` + `.NET 10` + WPF `--self-test`/`--smoke-test`, packaging verification, isolated `--test-install`/`--test-uninstall`, and `SHA256SUMS.txt` artifact upload; tag-triggered pre-release workflow (`release.yml`); and manual `workflow_dispatch` GitHub Pages workflow (`pages.yml`).
- **SHA-256 Verified Update Checker (`app/UpdateChecker.cs`):** Integrated into **Settings** with installed/available versions, manual check button, opt-in startup checking (disabled by default), stable/pre-release filtering, SemVer 2.0.0 comparison, configurable timeout, offline-safe fallback, and `SHA256SUMS.txt` verification before prompting to launch Setup.
- **Product Branding (`assets/`):** Original one-source-to-multiple-outputs vector logo (`omniaudio-logo.svg`), multi-resolution Windows icon (`OmniAudio.ico`: 16/24/32/48/64/256 px), 256 px mark, and `1280x640` social preview (`omniaudio-social-preview.png`).
- **Official Static Website (`docs/site/`):** Responsive, accessible, zero-dependency HTML/CSS site for GitHub Pages (`https://afrid995.github.io/OmniAudio/`) with real screenshots, downloads, shortcuts, troubleshooting, and version history.
- **Repository Professionalization:** Added `CONTRIBUTING.md`, `SECURITY.md`, `.github/ISSUE_TEMPLATE/` (`bug_report.yml`, `feature_request.yml`), `.github/PULL_REQUEST_TEMPLATE.md`, and updated `README.md` & `docs/USER_GUIDE.md`.

## v0.4.0 — Convenience, Stability & Performance (2026-12-09, Unpublished Development Milestone)
- **Global Keyboard Shortcuts (`GlobalHotkeyManager`):** Native Win32 `RegisterHotKey` (`MOD_NOREPEAT`) for `Ctrl+Alt+R`, `Ctrl+Alt+M`, `Ctrl+Alt+Up`, `Ctrl+Alt+Down`, `Ctrl+Alt+P`, `Ctrl+Alt+O`, and `Ctrl+Alt+I`, customizable in **Settings** with enable/disable toggle, duplicate/in-use conflict detection, persistence in `settings.json`, and clean unregistration on exit.
- **Compact Mini-Player (`MiniPlayerWindow`):** Unslop-aligned compact WPF window bound to the shared `MainViewModel` and single audio engine, with routing status, Start/Stop, Pause/Resume, direct source label, forwarded outputs list, master + peak meter, always-on-top toggle, theme sync, and virtual-screen-clamped position persistence.
- **Adaptive Resource & Polling Optimization:** Adaptive `DispatcherTimer` intervals (`500 ms` active+visible, `2000 ms` active+tray or idle+visible, `5000 ms` idle+minimized/tray), conditional Diagnostics report generation only when Diagnostics tab is visible, and zero-leak mini-player event unsubscription.
- **Reproducible Stability Suite (`scripts/stability-test.ps1`):** Automated desktop `--self-test` (hotkey conflict + mini-player sync/clamping), `--smoke-test`, UI memory/CPU/handle tracking, 5x rapid `--route` start/stop cycles, and 30s continuous live routing stability verification.

## v0.3.0 — UI/UX Transformation (2026-12-09, Unsigned Validation Build)
- Migrated desktop UI from Windows Forms to **WPF** (`net10.0-windows`, zero external NuGet dependencies) while preserving the `.NET 10` audio engine, `WorkerBridge` IPC, and `EndpointManager`.
- Added 6 dedicated workspaces: **Overview**, **Devices** (with expandable per-device settings), **Audio** (3-band EQ, manual delay, drift compensation, chirp calibration), **Profiles** (create/save/rename/load/delete + unavailable-device indicators), **Diagnostics** (telemetry + export), and **Settings** (`System`/`Light`/`Dark` themes, tray close behavior, version info).
- Added keyboard shortcuts (`Ctrl+1`..`Ctrl+6`, `Ctrl+R`, `Ctrl+P`, `Ctrl+M`), real `CapturePeak` level meter, and enhanced system tray menu (`Start/Stop`, `Pause/Resume`, `Master mute`, `Profiles` submenu).
- Fixed theme switching (`System`/`Light`/`Dark` radio selector + dynamic `StatusDot` + DWM frame repaint), `SwitchCheckBox` hit-testing, and `Forwarded master` / `Mute forwarded` labeling.

## v0.2.0 — Core Stabilization Release (2026-12-09)
- Driverless user-mode system-wide audio forwarding (`LiveRouter`, `LiveProcessor`, `ProcessCapture`) with per-output volume, mute, delay, 3-band biquad EQ, and microphone chirp delay calibration (`--calibrate`).
- Per-user single-instance guard, exclusive engine mutex, cell clamping, and self-contained `win-x64` installer/ZIP packaging.
