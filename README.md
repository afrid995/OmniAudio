<p align="center">
  <img src="assets/omniaudio-logo.svg" alt="OmniAudio logo" width="84" height="84">
</p>

# OmniAudio

**A universal multi-device audio routing system — one source, multiple outputs.**

OmniAudio routes live Windows system audio (or a single selected application's process tree) from a capture source to multiple physical output devices simultaneously, using native MMDevice/WASAPI APIs without installing virtual audio drivers. The capture source remains directly audible under Windows' normal playback path; OmniAudio controls apply to forwarded outputs.

- **Website (GitHub Pages source):** `docs/site/` (target URL: `https://afrid995.github.io/OmniAudio/`)
- **Repository:** `https://github.com/afrid995/OmniAudio`

## Current Capabilities (v0.5.0 Validation Build)

- **Native WPF Desktop Application (`OmniAudio.Desktop.exe`):** Software-rendered WPF UI on `.NET 10` (`net10.0-windows`) with six dedicated workspaces (**Overview**, **Devices**, **Audio**, **Profiles**, **Diagnostics**, **Settings**), local keyboard shortcuts (`Ctrl+1`..`Ctrl+6`, `Ctrl+R`, `Ctrl+P`, `Ctrl+M`), `System`/`Light`/`Dark` themes, and a process-isolated audio worker (`--engine` over same-user `NamedPipeServerStream`).
- **Global Keyboard Shortcuts:** Native Windows `RegisterHotKey` (`MOD_NOREPEAT`) shortcuts active even when minimized, hidden in the system tray, or unfocused (`Ctrl+Alt+R` Start/Stop, `Ctrl+Alt+M` Mute/Unmute, `Ctrl+Alt+Up`/`Down` ±5% master, `Ctrl+Alt+P` Pause/Resume, `Ctrl+Alt+O` Open main, `Ctrl+Alt+I` Toggle mini-player), customizable and toggleable in **Settings** with conflict reporting and JSON persistence.
- **Compact Mini-Player:** Theme-aware compact WPF control window (`MiniPlayerWindow`) accessible via sidebar, tray (`Toggle Mini-player`), and `Ctrl+Alt+I`, featuring routing status, Start/Stop, Pause/Resume, direct source display, forwarded outputs list with independent toggles/volume/mute, forwarded master + peak meter, optional always-on-top, and multi-monitor/DPI-clamped position persistence.
- **SHA-256 Verified Update Checker:** Optional GitHub Releases checker in **Settings** (automatic startup checking disabled by default) with SemVer comparison, stable/pre-release channel selection, configurable timeout, offline-safe fallback, and mandatory `SHA256SUMS.txt` verification before launching any downloaded Setup executable.
- **Enhanced System Tray (`NotifyIcon`):** Live status tooltip, `Open OmniAudio`, `Toggle Mini-player`, quick `Start / Stop routing`, `Pause / Resume`, `Master mute`, quick `Profiles` submenu, and `Exit`, paired with per-user single-instance protection, adaptive timer polling, and orphan-worker cleanup.
- **Live Capture & Fan-Out:** Shared-mode endpoint loopback (`AUDCLNT_STREAMFLAGS_LOOPBACK`) and Windows process-tree loopback (`VAD\Process_Loopback`, build 20348+), bounded 3-second SPSC `StereoQueue` per output, and Windows shared-mode conversion to canonical 48 kHz stereo float32.
- **Per-Output DSP:** Independent volume (`0–100%`), mute, manual delay (`0–2000 ms`), 3-band biquad EQ (`Bass 120 Hz`, `Mid 1 kHz`, `Treble 6 kHz`, `±12 dB`), 16-tap windowed-sinc resampling, and a bounded `±1000 ppm` occupancy-based drift servo.
- **Acoustic Delay Calibration (`--calibrate` / UI `Calibrate delay`):** Uses the default Windows microphone and sequential `-34 dBFS` 250 ms chirps (`300–3000 Hz`) with cross-correlation and SNR gating (`SNR >= 4.0`) to measure relative acoustic arrival times and populate delay offsets.
- **Endpoint Lifecycle & Safety:** Owning MTA `EndpointManager` with `IMMNotificationClient`, dynamic reconnect recovery, default-source tracking, and automatic exclusion of the capture source to prevent recursive feedback.
- **Packaging:** Self-contained `win-x64` portable ZIP and per-user installer/uninstaller in `dist/`.

## Build, Test, and Run

Windows x64, C#/.NET 10 LTS (`SDK 10.0.404` local in `.tools/dotnet`), plus `.NET Framework 4.x` probe fallback.

```powershell
# 1. Offline Framework probe fallback
.\scripts\build.ps1
.\scripts\test.ps1

# 2. Production CLI/engine (.NET 10)
.\scripts\build-production.ps1
.\scripts\test.ps1 -Production

# 3. Desktop UI & Self-Contained Release Packaging
.\scripts\build-desktop.ps1
.\scripts\package.ps1
```

Launch the self-contained desktop app directly:

```powershell
.\dist\OmniAudio\OmniAudio.Desktop.exe
```

Or run CLI diagnostics (`build\production\OmniAudio.exe` with `DOTNET_ROOT` set to `.tools\dotnet`):

```powershell
.\build\production\OmniAudio.exe --list
.\build\production\OmniAudio.exe --watch --seconds 60
.\build\production\OmniAudio.exe --play INDEX_OR_ID,INDEX_OR_ID --seconds 3
.\build\production\OmniAudio.exe --route --source default --outputs ID1,ID2 --seconds 30 [--process PID]
.\build\production\OmniAudio.exe --calibrate --outputs ID1,ID2
```

## Installation & Usage

1. **Per-User Installer (Recommended):** Download `OmniAudio-Setup-0.5.0.exe` (unsigned validation build) and run it to install for your Windows account under `%LocalAppData%\Programs\OmniAudio`, or extract the portable `OmniAudio-0.5.0-win-x64.zip` and run `OmniAudio.Desktop.exe`. Both bundles are self-contained (`win-x64`) and require no `.NET` SDK or virtual driver. Verify downloads against `SHA256SUMS.txt`.
2. **Routing Audio:** Play normal audio on your capture source (or select a running windowed application under **Application**), check **Route** on one or more output devices, and click **Start routing**. Adjust **Master %**, per-output **Volume %**, **Mute**, **Delay ms** (`0–2000 ms`), **Selected EQ (dB)** (`Bass / Mid / Treble ±12 dB`), or **Calibrate delay** (when idle).

## Known Limitations (Unsigned Validation Build — Not Production-Certified)

- **Direct-Source Limitation:** User-mode WASAPI loopback cannot silence or intercept the capture source's direct Windows playback; controls apply only to forwarded outputs.
- **No Virtual Drivers / No Many-to-Many Per-App Routing:** Concurrent many-to-many per-application routing and virtual audio drivers are out of scope.
- **Unsigned Binaries & Open Gates:** Binaries and installer are unsigned. Clean-VM installation, multi-hour soak testing, assistive-technology audit, and USB/wired/HDMI/dual-Bluetooth hardware combinations remain `NOT TESTED`. See [Known Limitations](docs/KNOWN_LIMITATIONS.md) and [Production Readiness Report](reports/PRODUCTION_READINESS_REPORT.md).

## Community, Security & Licensing

- [Contributing Guide](CONTRIBUTING.md) & [Security Policy](SECURITY.md)
- [Project Status](PROJECT_STATUS.md) & [Changelog](CHANGELOG.md)
- [User Guide](docs/USER_GUIDE.md), [Architecture](docs/ARCHITECTURE.md), & [Known Limitations](docs/KNOWN_LIMITATIONS.md)
- **License:** OmniAudio-owned source code is licensed under the [MIT License](LICENSE). Bundled `.NET 10` runtime notices are included in `DOTNET-LICENSE.txt`, `DOTNET-THIRD-PARTY-NOTICES.txt`, and [Dependencies](docs/DEPENDENCIES.md).
- [Architecture](docs/ARCHITECTURE.md), [Roadmap](docs/ROADMAP.md), [Dependencies](docs/DEPENDENCIES.md)
- [Independent Assessment](reports/INDEPENDENT_PROJECT_ASSESSMENT.md) & [Production Readiness Report](reports/PRODUCTION_READINESS_REPORT.md)
