# Changelog

## v0.3.0 — UI/UX Transformation (2026-12-09, Unsigned Validation Build)
- Migrated desktop UI from Windows Forms to **WPF** (`net10.0-windows`, zero external NuGet dependencies) while preserving the `.NET 10` audio engine, `WorkerBridge` IPC, and `EndpointManager`.
- Added 6 dedicated workspaces: **Overview**, **Devices** (with expandable per-device settings), **Audio** (3-band EQ, manual delay, drift compensation, chirp calibration), **Profiles** (create/save/rename/load/delete + unavailable-device indicators), **Diagnostics** (telemetry + export), and **Settings** (`System`/`Light`/`Dark` themes, tray close behavior, version info).
- Added keyboard shortcuts (`Ctrl+1`..`Ctrl+6`, `Ctrl+R`, `Ctrl+P`, `Ctrl+M`), real `CapturePeak` level meter, and enhanced system tray menu (`Start/Stop`, `Pause/Resume`, `Master mute`, `Profiles` submenu).
- Fixed theme switching (`System`/`Light`/`Dark` radio selector + dynamic `StatusDot` + DWM frame repaint), `SwitchCheckBox` hit-testing, and `Forwarded master` / `Mute forwarded` labeling.

## v0.2.0 — Core Stabilization Release (2026-12-09)
- Driverless user-mode system-wide audio forwarding (`LiveRouter`, `LiveProcessor`, `ProcessCapture`) with per-output volume, mute, delay, 3-band biquad EQ, and microphone chirp delay calibration (`--calibrate`).
- Per-user single-instance guard, exclusive engine mutex, cell clamping, and self-contained `win-x64` installer/ZIP packaging.
