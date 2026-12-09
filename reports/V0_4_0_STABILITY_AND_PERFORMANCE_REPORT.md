# OmniAudio v0.4.0 — Stability & Performance Report

**Date:** 9 December 2026  
**Branch:** `feature/v0.4.0-convenience-stability` (baselined on `v0.3.0`, commit `df79b62c393276780530e0fef0f2581c0569ec47`)  
**Scope:** Convenience (Global Keyboard Shortcuts, Compact Mini-Player), Extended Stability Testing, and Resource Optimization — preserving the finalized driverless system-wide routing architecture.

---

## 1. Implemented Changes

1. **Global Keyboard Shortcuts (`app/GlobalHotkeys.cs`, `app/Profiles.cs`, `app/MainWindow.xaml`):**
   - Native Win32 `RegisterHotKey` / `UnregisterHotKey` with `MOD_NOREPEAT` (`0x4000`) attached via `HwndSource` (`WM_HOTKEY`).
   - Seven default bindings: `Ctrl+Alt+R` (ToggleRouting), `Ctrl+Alt+M` (ToggleMute), `Ctrl+Alt+Up` (MasterUp +5%), `Ctrl+Alt+Down` (MasterDown -5%), `Ctrl+Alt+P` (TogglePause), `Ctrl+Alt+O` (OpenMain), `Ctrl+Alt+I` (ToggleMiniPlayer).
   - Customizable in **Settings** (`Apply shortcuts`, `Reset defaults`, `Enable` toggle), with invalid/duplicate/Win32-in-use conflict reporting, JSON persistence (`settings.json`), and clean `Dispose()` unregistration on exit.
   - Existing local shortcuts (`Ctrl+1`..`Ctrl+6`, `Ctrl+R`, `Ctrl+P`, `Ctrl+M`) preserved.

2. **Compact Mini-Player (`app/MiniPlayerWindow.xaml`, `app/MiniPlayerWindow.xaml.cs`):**
   - Compact WPF control window styled with `Styles.xaml` and synchronized with `ThemeManager` (`System`, `Light`, `Dark`).
   - Bound directly to the shared `MainViewModel` and single `WorkerBridge` engine (no duplicate routing engine).
   - Displays routing status dot/text, Start/Stop, Pause/Resume, resolved direct source, forwarded master slider/mute, real `CapturePeak` bar, compact forwarded outputs list (toggle/volume/mute), `Always on top` toggle, and `Open main`.
   - Clamps and persists `MiniPlayerLeft`, `MiniPlayerTop`, and `MiniPlayerAlwaysOnTop` within `SystemParameters.VirtualScreen*` bounds.
   - Accessible from the main sidebar, system tray (`Toggle Mini-player`), and `Ctrl+Alt+I`.

3. **Resource Optimization (`app/MainWindow.xaml.cs`):**
   - Adaptive `DispatcherTimer` polling intervals in `UpdateTimerInterval()`: `500 ms` when routing & visible, `2000 ms` when routing in tray or idle & visible, and `5000 ms` when idle & minimized/tray.
   - Conditional Diagnostics report formatting (`vm.ApplyWorkerStatus(st, vm.ActiveTab == WorkspaceTab.Diagnostics && IsVisible)`).
   - On-demand `MiniPlayerWindow` creation with explicit `vm.PropertyChanged` unsubscription on close.

---

## 2. Before / After Performance Comparison

Measured on Windows x64 (`dist\OmniAudio\OmniAudio.Desktop.exe` self-contained, `RenderMode.SoftwareOnly`):

| State | v0.3.0 Baseline | v0.4.0 Measured | Delta / Notes |
| --- | --- | --- | --- |
| **UI Startup (2s)** | `128.9 MB` WS / `61.8 MB` Private (`0.734 s` CPU) | `129.7 MB` WS / `62.3 MB` Private (`0.766 s` CPU) | `+0.8 MB` WS (`+0.5 MB` Private) for hotkey/mini-player code |
| **UI Idle (+5s)** | `133.8 MB` WS / `62.8 MB` Private (`1.234 s` CPU) | `134.5 MB` WS / `63.2 MB` Private (`1.234 s` CPU) | Steady `664` handles |
| **UI Idle (+10s)** | Not recorded | `134.8 MB` WS / `63.4 MB` Private (`+0.031 s` CPU / 5s) | `~0.6%` of 1 core idle CPU; `664` handles (0 growth) |
| **UI Minimized / Background (+5s)** | `136.5 MB` WS / `63.4 MB` Private (`1.453 s` CPU, tray) | `134.8 MB` WS / `63.4 MB` Private (`+0.016 s` CPU / 5s) | `~0.3%` of 1 core (`5000 ms` adaptive timer); `664` handles |
| **Audio Engine (30s live route)** | `~34–50 MB` WS | `34.6 -> 35.1 MB` WS / `13.1 -> 13.3 MB` Private (`0.313 s` CPU) | `321` handles constant; `0` dropped, `0` starved |

**Note on Working Set Target:** Proposed targets were `<120 MB` idle WS and `<100 MB` tray WS without artificial `EmptyWorkingSet` trimming. Measured WPF + .NET 10 + `NotifyIcon` working set stabilized at `134.8 MB` WS (`63.4 MB` Private), which is within `~1 MB` of the v0.3.0 baseline while holding idle/minimized CPU near zero (`0.016–0.031 s` per 5s interval) and zero handle growth.

---

## 3. Automated & Reproducible Stability Test Results

Executed via `scripts/stability-test.ps1 -ContinuousSeconds 30 -RapidCycles 5` (UTC `2026-12-09T10:08:14Z`):

| Test | Scope & Method | Result |
| --- | --- | --- |
| **Core Regression Suites** | `scripts/test.ps1` & `scripts/test.ps1 -Production` | **PASS** (`972,993` core assertions, `20` live DSP checks, `23` endpoint-manager assertions) |
| **Desktop Self-Test** | `OmniAudio.Desktop.exe --self-test` (profiles, preferences, `HwndSource` hotkey invalid/duplicate conflicts, 10x `MiniPlayerWindow` open/close + virtual-screen clamping + ViewModel state sync) | **PASS** (`exit=0`) |
| **Desktop Smoke Test** | `OmniAudio.Desktop.exe --smoke-test` | **PASS** (`exit=0`) |
| **UI Visual Inspection** | `OmniAudio.Desktop.exe --capture-ui` (all 6 main workspaces + `v040-mini-dark.png` + `v040-mini-light.png`) | **PASS** (`exit=0`, zero clipping after `MiniPlayerWindow` border padding fix) |
| **Rapid Start/Stop Cycles** | `5 x 2s` live `--route` (`default` `Digital Output ()` -> `Speaker (Realtek(R) Audio)`) | **PASS** (`5/5` cycles exited `0`, clean disposal) |
| **Continuous Live Routing (30s, Silent)** | `30s` live `--route` with 5s resource sampling | **PASS** (`exit=0`, `1,445,760` frames rendered, `queue=0`, `dropped=0`, `starved=0`, `error=`, `API=PASS; SIGNAL=SILENT_SOURCE`) |
| **Continuous Live Routing (30s, Non-Silent)** | `30s` live `--route` capturing `-34 dBFS` 440 Hz tone | **PASS** (`exit=0`, `captured=1,455,360`, `nonzero=2,905,868`, `peak=0.0200`, `frames=1,410,240`, `queue=4335`, `dropped=0`, `starved=0`, `correctionPpm=0.94`, `WS=35.6->36.1 MB`, `Private=12.7->12.8 MB`, `CPU=0.453s`, `Handles=319`, `SIGNAL=DETECTED`) |
| **Manual User Validation (Initial Pass)** | User tested 23 items on live hardware | **21/23 PASS** (`Global shortcuts` 9/9 PASS, `Stability` 5/5 PASS including BT disconnect/reconnect & Windows sleep/wake; `Mini-player` 7/9 PASS — `Always-on-top` & `Light/Dark/System themes` failed, now fixed and verified in `--self-test`, awaiting user re-check) |
| **UI Shutdown & Cleanup** | `CloseMainWindow()` + leftover `OmniAudio.Desktop` check | **PASS** (`leftover processes=0`) |
| **Isolated Packaging** | `OmniAudio-Setup-0.4.0.exe --test-install` + `Uninstall.exe --test-uninstall` | **PASS** (`exit=0`, `existsAfterUninstall=False`) |

---

## 4. Untested / Manual Boundaries (Honest Status)

- **30-Minute & 8-Hour Continuous Non-Silent Soaks:** `NOT TESTED` in this session (bounded to the `30s` non-silent live routing run above; reproducible via `.\scripts\stability-test.ps1 -ContinuousSeconds 1800 -NonSilent` and `-ContinuousSeconds 28800 -NonSilent`).
- **Mini-Player Defect Re-Confirmation:** `Always-on-top` (`SetWindowPos` `HWND_TOPMOST`) and `Light/Dark/System` theme verification were fixed and pass automated `DesktopTests()`, awaiting user manual re-confirmation (`2` items).
- **Physical Listening on `30s` Non-Silent Tone:** `AUDIBILITY=UNCONFIRMED` for the automated CLI `-34 dBFS` run (`Simultaneous audible playback`, `Bluetooth disconnect/reconnect`, and `Windows sleep/wake recovery` were confirmed **PASS** by the user in manual validation).
- **Release Certification:** `OmniAudio-0.4.0` remains an **unsigned validation build**, not production-certified.
