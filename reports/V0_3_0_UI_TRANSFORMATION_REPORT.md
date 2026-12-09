# OmniAudio v0.3.0 — UI/UX Transformation Report

**Date:** 2026-12-09 (Asia/Calcutta, UTC+05:30)  
**Branch:** `feature/v0.3.0-ui-transformation`  
**Status:** **Unsigned Validation Build — Not Production-Certified**

---

## 1. UI Technology Decision

| Criterion | WinForms (v0.2.0) | WPF (`.NET 10`, Selected) | WinUI 3 / Avalonia |
|---|---|---|---|
| Native Windows integration | Built-in | Built-in + DWM dark titlebar + `NotifyIcon` | External SDK / NuGet |
| Visual customization | GDI+ limits dark combos/switches | Full `ControlTemplate`s & `DynamicResource` | Heavyweight / extra deps |
| Offline `.NET 10` build | Yes | **Yes (zero new NuGet packages)** | No (requires extra packs) |
| DPI scaling & vector icons | Mixed | Hardware-accelerated Per-Monitor V2 + vector `Path` | Yes |
| Engine & IPC reuse | Direct | **100% preserved (`WorkerHost`, `LiveRouter`)** | Direct |

**Decision:** Migrated the desktop presentation layer to **WPF (`UseWPF=true`, `UseWindowsForms=true` for `NotifyIcon`)** on `net10.0-windows` (`win-x64`) with zero third-party dependencies.

---

## 2. Design System & Implemented Workspaces

- **Unslop Design System (`app/Styles.xaml`, `app/ThemeManager.cs`):** Neutral graphite/slate surfaces (`#141619`/`#1C1F24` dark, `#F4F5F7`/`#FFFFFF` light), 1px hairlines, restrained steel-blue accent (`#2563EB` / `#4F8BFF`), zero hue gradients/glows, `16px` `1.5px`-stroke vector icons, and tabular `Consolas` telemetry.
- **Six Workspaces (`app/MainWindow.xaml`, `app/MainViewModel.cs`):**
  1. **Overview (`Ctrl+1`):** Status dot, `Start/Stop routing` (`Ctrl+R`), `Pause/Resume` (`Ctrl+P`), `Capture from`, `Application filter`, isolated `Direct source` banner (no misleading controls), `Forwarded master` slider + `Mute forwarded` (`Ctrl+M`), real `CapturePeak` meter, and `Forwarded outputs` list.
  2. **Devices (`Ctrl+2`):** Full endpoint list with adapter/enumerator/format and expandable `Advanced settings` (Volume, Delay `0–2000 ms`, Mute), automatically hidden for `Direct source`.
  3. **Audio (`Ctrl+3`):** Per-output 3-band EQ (`Bass 120 Hz`, `Mid 1 kHz`, `Treble 6 kHz`, `±12 dB`), manual delay, `Compensate clock drift` switch, and microphone chirp `Calibrate delay`.
  4. **Profiles (`Ctrl+4`):** Create/save, rename, load, and delete local profiles (`profiles.json`) with unavailable-device indicators.
  5. **Diagnostics (`Ctrl+5`):** Capture/render telemetry and `Export diagnostics`.
  6. **Settings (`Ctrl+6`):** `System default` / `Light` / `Dark` theme radio selector (`settings.json`), `Minimize to system tray when closing window`, and `v0.3.0` info.
- **Enhanced System Tray:** Live status tooltip, `Open OmniAudio`, `Start/Stop routing`, `Pause/Resume`, `Master mute`, `Profiles` submenu, and `Exit`.

---

## 3. Validation, Fixes, and Performance Comparison

- **Automated Suites (Final Revision):**
  - `scripts/test.ps1` & `scripts/test.ps1 -Production`: **PASS** (`972,993` core + `23` endpoint-manager + `20` live DSP/EQ/calibration assertions).
  - `OmniAudio.Desktop.exe --self-test`: **PASS** (`exit=0`, includes `PreferencesStore` & `MainViewModel` state/clamping/direct-source/master-mute/enable-disable tests).
  - `OmniAudio.Desktop.exe --smoke-test`: **PASS** (`exit=0`).
  - `OmniAudio-Setup-0.3.0.exe --test-install` / `Uninstall.exe --test-uninstall`: **PASS** (`exit=0`, `remaining=False`).
- **Manual Hardware & UI Validation (`Realtek` + `realme Buds N1`):**
  - User validated **34** checks: **27 Passed** (all 6 workspaces, shortcuts, resizing, simultaneous audio, live peak meter, independent volume/mute/delay/EQ, calibration, Bluetooth disconnect/reconnect, profiles, tray Start/Stop/profiles/restore/exit) and **7 Failed** (Light/Dark/System themes, `SwitchCheckBox` hit-test, `Master volume` / `Master mute` / `Tray master mute`).
  - **Fixes Applied & Re-Verified:** Replaced `ThemeCombo` with 1-click `System default` / `Light` / `Dark` radio buttons, bound `StatusDot` via `SetResourceReference`, added `SWP_FRAMECHANGED` DWM titlebar repaint, added `Background="Transparent"` to `SwitchCheckBox` for full-area hit-testing, and clarified `Forwarded master` / `Mute forwarded` labels (direct source remains unaffected by design). User re-tested all 7 previously failed checks on the optimized `v0.3.0` build and confirmed **PASS** (`34/34` total).
- **Performance Comparison (v0.2.0 WinForms vs. v0.3.0 Baseline vs. v0.3.0 Optimized WPF):**
  - Audio engine / `--engine` worker: unchanged (`~34–50 MB` working set).
  - **v0.2.0 WinForms UI:** `~71–84 MB` working set.
  - **v0.3.0 WPF Baseline (Hardware D3D9on12):** `279.4 MB` working set / `214.2 MB` private bytes at startup (`0.938s` CPU); `282.6 MB` WS / `210.3 MB` private bytes idle (`1.344s` CPU) due to loading `igc64.dll` (67.4 MB) and `igd12*` / D3D12 driver modules (~133 MB+ modules).
  - **v0.3.0 WPF Optimized (`RenderMode.SoftwareOnly` + adaptive timer + deferred diagnostics formatting):**
    - Startup (`1.5s`): `128.9 MB` working set / `61.8 MB` private bytes / `0.734s` CPU (**-53.9% WS, -71.1% Private Bytes**).
    - Idle (`+5s`): `133.8 MB` working set / `62.8 MB` private bytes / `1.234s` CPU (below 150 MB target).
    - Tray-only (`+5s`): `136.5 MB` working set / `63.4 MB` private bytes / `1.453s` cumulative CPU (`2000 ms` active / `5000 ms` idle timer).
- **Screenshots (`reports/evidence/v0.3.0/`):**
  - [v030-overview-light.png](evidence/v0.3.0/v030-overview-light.png)
  - [v030-overview-dark.png](evidence/v0.3.0/v030-overview-dark.png)
  - [v030-devices-dark.png](evidence/v0.3.0/v030-devices-dark.png)
  - [v030-audio-dark.png](evidence/v0.3.0/v030-audio-dark.png)
  - [v030-profiles-dark.png](evidence/v0.3.0/v030-profiles-dark.png)
  - [v030-diagnostics-dark.png](evidence/v0.3.0/v030-diagnostics-dark.png)
  - [v030-settings-dark.png](evidence/v0.3.0/v030-settings-dark.png)
  - [v030-overview-min-780x560.png](evidence/v0.3.0/v030-overview-min-780x560.png)

---

## 4. Remaining Limitations

- **Direct-Source Limitation:** User-mode loopback cannot silence the capture source; `Forwarded master` / `Mute forwarded` affect forwarded outputs only.
- **Open Release Gates:** Unsigned binaries, clean-VM installation, multi-hour soak, assistive-technology audit, and USB/wired/HDMI/dual-Bluetooth hardware remain `NOT TESTED`.
