# OmniAudio

**A universal multi-device audio routing system — one source, multiple outputs.**

OmniAudio routes live Windows system audio (or a single selected application's process tree) from a capture source to multiple physical output devices simultaneously, using native MMDevice/WASAPI APIs without installing virtual audio drivers. The capture source remains directly audible under Windows' normal playback path; OmniAudio controls apply to forwarded outputs.

## Current Capabilities (v0.3.0 Validation Build)

- **Native WPF Desktop Application (`OmniAudio.Desktop.exe`):** Hardware-accelerated WPF UI on `.NET 10` (`net10.0-windows`) with six dedicated workspaces (**Overview**, **Devices**, **Audio**, **Profiles**, **Diagnostics**, **Settings**), keyboard shortcuts (`Ctrl+1`..`Ctrl+6`, `Ctrl+R`, `Ctrl+P`, `Ctrl+M`), `System`/`Light`/`Dark` themes, and a process-isolated audio worker (`--engine` over same-user `NamedPipeServerStream`).
- **Enhanced System Tray (`NotifyIcon`):** Live status tooltip, `Open OmniAudio`, quick `Start / Stop routing`, `Pause / Resume`, `Master mute`, quick `Profiles` submenu, and `Exit`, paired with per-user single-instance protection and orphan-worker cleanup.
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

1. **Per-User Installer (Recommended):** Download `OmniAudio-Setup-0.3.0.exe` (unsigned validation build) and run it to install for your Windows account under `%LocalAppData%\Programs\OmniAudio`, or extract the portable `OmniAudio-0.3.0-win-x64.zip` and run `OmniAudio.Desktop.exe`. Both bundles are self-contained (`win-x64`) and require no `.NET` SDK or virtual driver.
2. **Routing Audio:** Play normal audio on your capture source (or select a running windowed application under **Application**), check **Route** on one or more output devices, and click **Start routing**. Adjust **Master %**, per-output **Volume %**, **Mute**, **Delay ms** (`0–2000 ms`), **Selected EQ (dB)** (`Bass / Mid / Treble ±12 dB`), or **Calibrate delay** (when idle).

## Known Limitations (Unsigned Validation Build — Not Production-Certified)

- **Direct-Source Limitation:** User-mode WASAPI loopback cannot silence or intercept the capture source's direct Windows playback; controls apply only to forwarded outputs.
- **No Virtual Drivers / No Many-to-Many Per-App Routing:** Concurrent many-to-many per-application routing and virtual audio drivers are out of scope.
- **Unsigned Binaries & Open Gates:** Binaries and installer are unsigned. Clean-VM installation, multi-hour soak testing, assistive-technology audit, and USB/wired/HDMI/dual-Bluetooth hardware combinations remain `NOT TESTED`. See [Known Limitations](docs/KNOWN_LIMITATIONS.md) and [Production Readiness Report](reports/PRODUCTION_READINESS_REPORT.md).

## Documentation & Reports

- [Project Status](PROJECT_STATUS.md) — Current checkpoint, completed work, and open gates
- [User Guide](docs/USER_GUIDE.md) & [Known Limitations](docs/KNOWN_LIMITATIONS.md)
- [Architecture](docs/ARCHITECTURE.md), [Roadmap](docs/ROADMAP.md), [Dependencies](docs/DEPENDENCIES.md)
- [Independent Assessment](reports/INDEPENDENT_PROJECT_ASSESSMENT.md) & [Production Readiness Report](reports/PRODUCTION_READINESS_REPORT.md)
