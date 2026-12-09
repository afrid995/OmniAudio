# OmniAudio — Independent Project Assessment and Testing

**Assessment Date:** 2026-12-09 (Asia/Calcutta, UTC+05:30)  
**Reviewer Role:** Independent Windows Audio / QA / Technical Reviewer  
**Scope:** Inspection, execution, testing, and assessment only. Zero application source-code changes were made.

---

## 1. Executive Summary

OmniAudio is a Windows x64 user-mode multi-output audio routing application built on **C# / .NET 10 LTS** (with a maintained **.NET Framework 4.x** probe fallback), direct **MMDevice/WASAPI COM interop**, **Windows Forms** desktop UI, and a **per-user self-contained installer**.

Contrary to `README.md`, `docs/ROADMAP.md`, and `docs/PROJECT_OVERVIEW.md` (which still describe the repository as Phase 0/1 only), Codex progressed substantially further into live system loopback capture, process-tree capture, bounded stereo fan-out queues, sinc-interpolated drift-compensated DSP, dynamic endpoint recovery, a process-isolated desktop GUI with tray/profiles/themes, and local release packaging (`dist/`).

**Key Verdict:**
- **Builds & Unit Tests:** All three build targets (`OmniAudio.Probe.exe`, `OmniAudio.dll`, `OmniAudio.Desktop.exe`) compile cleanly with 0 warnings/errors, and all offline regression suites pass (`972,990` core assertions + `23` endpoint-manager + `17` live DSP/queue + desktop profile roundtrip tests).
- **Physical Audio Routing:** User-confirmed **simultaneous live audio** on `Headphones (realme Buds N1)` + `Speaker (Realtek(R) Audio)` and **automatic recovery** on Bluetooth disconnect/reconnect during desktop GUI testing.
- **Confirmed Blocking / High-Priority Defects Found During Assessment:**
  1. **P1 High — No Single-Instance Guard (`app/DesktopProgram.cs`):** Multiple `OmniAudio.Desktop.exe` UI + `--engine` worker pairs can run and route simultaneously. During live testing, 4 UI instances (2 active engines) ran concurrently, causing **Mute** in one window to appear broken because the second engine kept forwarding audio.
  2. **P1 High — `Direct source` Row Controls Left Editable (`app/MainWindow.cs`):** Only the `Route` checkbox (`Cells[0]`) is marked `ReadOnly` on the `Direct source` row; `Volume %`, `Mute`, and `Delay ms` remain editable even though OmniAudio never alters or mutes the direct source.
  3. **P1 High — Dark Theme Unreadable Grid Text (`app/MainWindow.cs`):** `SetTheme()` does not update per-row `row.DefaultCellStyle.ForeColor` set by `UpdateSourceRows()`, leaving active output text dark (`#1E2832`) on a dark background (`#1E2228`).
  4. **P1 High — `Uninstall.exe --test-uninstall` Self-Delete Failure (`installer/Setup.cs`):** Running `--test-uninstall` from inside the target directory fails (`Exit=1`, `UnauthorizedAccessException` on `Uninstall.exe`).
  5. **P1 High — Unexplained Historical Intermittent Silence & CLI Reconnect Failure:** The 5-minute monitored CLI reconnect test (`reports/evidence/application/reconnect-live-retest.txt`) ended with `Exit=3` (`API=FAIL`, `Selected endpoint is not active`), and the earlier Phase 1 intermittent single-output silence remains unexplained.
  6. **P2 Medium — Documentation Drift & Stale Packaging:** Core docs (`README.md`, `docs/ROADMAP.md`, `docs/PROJECT_OVERVIEW.md`, `docs/ARCHITECTURE.md`) do not reflect Phases 2–4, `src/Program.cs` was edited after `dist/` was packaged, and `PROJECT_STATUS.md` lists a finished test as still running.

---

## 2. Current Project Implementation Status

- **Technology Stack:**
  - Production CLI/Engine: C# / .NET 10 LTS (`10.0.404` SDK local in `.tools/dotnet`), `net10.0-windows`, `x64`, `TreatWarningsAsErrors=true`, `EnableNETAnalyzers=true`, zero external NuGet dependencies.
  - Desktop UI: Windows Forms (`app/OmniAudio.Desktop.csproj`, `0.2.0`), launching a child worker (`OmniAudio.Desktop.exe --engine <pipe>`) over `NamedPipeServerStream` (`PipeOptions.CurrentUserOnly`).
  - Fallback Probe: C# 5 / .NET Framework 4.x x64 (`scripts/build.ps1` -> `build\OmniAudio.Probe.exe`) sharing `src\*.cs`.
  - Installer/Uninstaller: C# 5 / .NET Framework 4.x WinExe (`installer\Setup.cs`) embedding `dist\OmniAudio-0.2.0-win-x64.zip` as `payload.zip`.
- **Architecture Implemented:**
  - `EndpointManager` + `WindowsEndpointSource`: Owning MTA thread with `IMMNotificationClient` callbacks signaling an `AutoResetEvent`, atomic immutable `EndpointSnapshot` publication, 5-second reconciliation, and stale-state retention on error.
  - `LiveRouter` + `LiveOutput` + `LiveAudioSession`: Loopback capture (`AUDCLNT_STREAMFLAGS_LOOPBACK` or `VAD\Process_Loopback` via `ActivateAudioInterfaceAsync`), canonical 48 kHz stereo float32 shared-mode conversion (`0x88040000U`), lock-free SPSC `StereoQueue` (3-second capacity), independent per-output MTA render threads, `StopOutputs()` on source/default transitions to prevent recursive capture.
  - `LiveProcessor`: 16-tap / 256-phase windowed-sinc resampler, 80 ms target jitter reserve + `0–2000 ms` delay, bounded `±1000 ppm` occupancy-based drift servo, 960-sample gain/mute ramp, starvation tail-discard.
  - `MainWindow` + `WorkerBridge` + `ProfileStore`: WinForms UI, `NotifyIcon` tray, light/dark theme, local `%LocalAppData%\OmniAudio\profiles.json`, diagnostics export.
- **Documentation vs. Source Code Accuracy:**
  - **Accurate:** `PROJECT_STATUS.md`, `docs/USER_GUIDE.md`, `docs/KNOWN_LIMITATIONS.md`, `docs/DEPENDENCIES.md`.
  - **Outdated / Contradicts Source:** `README.md`, `docs/ROADMAP.md`, `docs/PROJECT_OVERVIEW.md`, and `docs/ARCHITECTURE.md` still state that no GUI, system-audio forwarding, or synchronization engine exists.

---

## 3. Completed and Incomplete Milestones

| Milestone | Status | Notes |
|---|---|---|
| Phase 0: Native audio probe & feasibility | **Completed** | `build\OmniAudio.Probe.exe` and `reports/PHASE_0_FEASIBILITY_REPORT.md` |
| Phase 0.1: Physical baseline & telemetry | **Completed** | Realtek + Samsung Miracast & Realtek + Realme baselines recorded |
| Phase 1: Endpoint manager & .NET 10 stack | **Completed** | `EndpointManager`, `IMMNotificationClient`, local `.tools/dotnet` SDK |
| Phase 2: Live loopback, DSP, recovery | **Completed (with open reliability gates)** | `LiveRouter`, `LiveProcessor`, `ProcessCapture`; CLI reconnect retest failed (`Exit=3`) |
| Phase 3: Native Windows Forms UI & profiles | **Completed (with UI/UX bugs)** | `MainWindow`, `WorkerHost`, `Profiles`; dark theme, sizing, mute UX defects found |
| Phase 4: Self-contained ZIP & per-user setup | **Completed (with minor test-mode bug)** | `dist/` artifacts built; `src/Program.cs` edited 3 min after packaging |
| Phase 5: Extended validation & release gates | **Incomplete** | Acoustic sync unmeasured; extended soak, clean VM, AT review, USB/wired/HDMI/2-BT `NOT TESTED` |

---

## 4. Actual Build and Test Results

All builds and tests below were executed on **2026-12-09** with zero source modifications:

| Check / Command | Outcome | Observed Output / Notes |
|---|---|---|
| `.\scripts\build.ps1` | **PASS** | `build\OmniAudio.Probe.exe` (x64, C# 5, .NET Framework 4.x) built |
| `.\scripts\test.ps1` | **PASS** | `23` endpoint manager + `17` live DSP + `972,990` self-test assertions; 10 invalid CLI args exited `2` |
| `.\scripts\build-production.ps1` | **PASS** | `build\production\OmniAudio.dll` built; `0 Warning(s)`, `0 Error(s)` |
| `.\scripts\test.ps1 -Production` | **PASS** | `23` + `17` + `972,990` assertions; `--help` exit `0`; 10 invalid CLI args exited `2` |
| `.\scripts\build-desktop.ps1` | **PASS** | `build\desktop\OmniAudio.Desktop.dll` built; `0 Warning(s)`, `0 Error(s)` |
| `build\desktop\OmniAudio.Desktop.exe --self-test` | **PASS** | Exit `0`; `build\desktop\desktop-tests.txt` updated (`PASS: core regressions; profile roundtrip; invalid profile rejection; worker configuration`) |
| `build\desktop\OmniAudio.Desktop.exe --smoke-test` | **PASS** | Exit `0`; UI launched and auto-closed after 4 timer ticks |
| `dist\OmniAudio\OmniAudio.Desktop.exe --self-test` | **PASS** | Exit `0` without `DOTNET_ROOT` (self-contained runtime verified) |
| `dist\OmniAudio-Setup-0.2.0.exe --test-install <tmp>` | **PASS** | Exit `0`; extracted `278` files + `.omniaudio-install` marker |
| `<tmp>\Uninstall.exe --test-uninstall <tmp>` | **FAIL** | Exit `1`; `UnauthorizedAccessException: Access to the path 'Uninstall.exe' is denied.` (self-deletion lock) |
| `dist\SHA256SUMS.txt` verification | **PASS** | Both `OmniAudio-0.2.0-win-x64.zip` (`1A586850...`) and `OmniAudio-Setup-0.2.0.exe` (`D022F731...`) match |
| `build\production\OmniAudio.exe --list` | **PASS** | Exit `0`; enumerated 25 endpoints (`2 ACTIVE`, `10 UNPLUGGED`, `13 NOT_PRESENT`) |
| `build\production\OmniAudio.exe --watch --seconds 2` | **PASS** | Exit `0`; `callbacks=0; refreshes=1; cleanup=completed` |
| `--route --source <realme> --outputs <realme> --seconds 2` | **PASS** | Exit `2`; `INPUT ERROR: Outputs must be unique and exclude the capture source` |
| `--route --source <realme> --outputs <realtek> --seconds 2` (3x repeated, silent source) | **API=FAIL (Exit 3)** | Ran cleanly in `2281 ms`, `2246 ms`, `2252 ms` with clean disposal, but exited `3` (`captured=0` because no audio was playing on source) |

---

## 5. Application Launch Instructions

- **Desktop App (Self-Contained, Recommended for Interactive Use):**
  Run `dist\OmniAudio\OmniAudio.Desktop.exe` directly (no `.NET` SDK or `DOTNET_ROOT` required).
- **Desktop App (Build Output):**
  ```powershell
  $env:DOTNET_ROOT = "d:\OmniAudio\.tools\dotnet"
  $env:DOTNET_ROOT_X64 = $env:DOTNET_ROOT
  .\build\desktop\OmniAudio.Desktop.exe
  ```
- **Production CLI (`build\production\OmniAudio.exe`, requires `DOTNET_ROOT`):**
  ```powershell
  .\build\production\OmniAudio.exe --list
  .\build\production\OmniAudio.exe --watch --seconds 60
  .\build\production\OmniAudio.exe --play <ID1>,<ID2> --seconds 3
  .\build\production\OmniAudio.exe --route --source default --outputs <ID> --seconds 30 [--process <PID>]
  ```
- **Framework Probe Fallback:** `.\build\OmniAudio.Probe.exe --list` (or `--play` / `--interactive` / `--route` / `--watch` / `--self-test`).

---

## 6. Feature Completion Matrix

| Feature | Status | Source References | Test Evidence | Remaining Work |
|---|---|---|---|---|
| Audio endpoint detection | **IMPLEMENTED AND VERIFIED** | `src/EndpointManager.cs`, `src/WindowsEndpointSource.cs`, `src/EndpointSnapshot.cs` | `--list`, `--watch`, UI grid, 23 `EndpointManagerTests` assertions | None for core detection |
| Simultaneous multi-device playback | **IMPLEMENTED AND VERIFIED** | `src/Program.cs`, `src/LiveRouter.cs`, `app/MainWindow.cs` | `--play` pair `2/2` exit `0`; user confirmed audible on Realtek + Realme in GUI | Investigate historical intermittent silence (`PHASE_1_ENDPOINT_MANAGEMENT_REPORT.md`) |
| Live system-wide audio capture & distribution | **IMPLEMENTED AND VERIFIED** | `src/LiveRouter.cs`, `src/LiveAudioSession.cs` | User confirmed live browser/media audio forwarded simultaneously to Realtek + Realme | Extended multi-hour soak testing |
| Application-specific audio routing | **IMPLEMENTED BUT UNVERIFIED** | `src/ProcessCapture.cs`, `app/MainWindow.cs` (`RefreshApplications`) | Prior `process-capture-retest.txt` API PASS; not re-verified audibly in this assessment | Live audible verification in GUI; per-tab isolation is an OS limitation (process-tree only) |
| Master & individual volume controls | **PARTIALLY IMPLEMENTED** | `src/LiveDsp.cs`, `app/MainWindow.cs` | Synthetic DSP test (`gain=0.25`) PASS; UI accepts 0–100% | `Direct source` row `Volume %` cell should be `ReadOnly`; not audibly verified individually here |
| Individual mute/unmute | **IMPLEMENTED BUT FAILING** | `src/LiveDsp.cs`, `app/MainWindow.cs`, `app/DesktopProgram.cs` | Synthetic mute ramp PASS; **user could not mute in GUI** due to multi-instance routing + editable `Direct source` Mute cell | Add single-instance guard; make `Direct source` `Mute` cell `ReadOnly` |
| Audio format conversion & resampling | **IMPLEMENTED AND VERIFIED** | `src/LiveAudioSession.cs`, `src/LiveDsp.cs` | Realme (`44100 Hz` in `--list` / `48000 Hz` stream) + Realtek (`48000 Hz`) worked; 16-tap sinc resampler + 17 `LiveTests` PASS | Test non-48kHz / multichannel / PCM16-24 endpoints |
| Per-device latency adjustment | **IMPLEMENTED BUT UNVERIFIED** | `src/LiveDsp.cs` (`DelayMs` 0–2000), `app/MainWindow.cs` | Synthetic delay reserve test PASS; UI `Delay ms` column present | Physical delay audibility check; make `Direct source` `Delay ms` cell `ReadOnly`; acoustic calibration |
| Clock drift detection & correction | **PARTIALLY IMPLEMENTED** | `src/LiveDsp.cs` (`CorrectionPpm` ±1000 ppm), `src/LiveRouter.cs` (`ClockPpm`) | Telemetry + bounded servo verified in `LiveTests` & logs; `clockPpm` noisy (`-102` to `+216 ppm`) | Physical acoustic synchronization & drift measurement (`NOT TESTED`) |
| Dynamic device addition & removal | **IMPLEMENTED AND VERIFIED** | `src/EndpointManager.cs`, `src/WatchCommand.cs`, `app/MainWindow.cs` | `EndpointManagerTests` + `watch-physical.txt` + GUI disconnect/reconnect test | None for endpoint tracking |
| Automatic reconnection & stream recovery | **PARTIALLY IMPLEMENTED** | `src/LiveRouter.cs` (`LiveOutput.Run`), `app/MainWindow.cs` | **GUI:** User confirmed audio recovered on Realme reconnect. **CLI:** `reconnect-live-retest.txt` failed (`Exit=3`, `Selected endpoint is not active`) | Reconcile CLI vs GUI recovery behavior; handle `Outputs` becoming empty on default switch |
| Output profiles & saved configurations | **IMPLEMENTED BUT UNVERIFIED** | `app/Profiles.cs`, `app/MainWindow.cs` | `DesktopProgram --self-test` roundtrip & invalid JSON rejection PASS | Interactive GUI Save/Load/Delete verification |
| Equalizer | **NOT IMPLEMENTED** | `docs/KNOWN_LIMITATIONS.md` ("No EQ is included") | Verified absent in `src/` and `app/` | Implement DSP EQ bands + UI if desired |
| System tray integration | **PARTIALLY IMPLEMENTED** | `app/MainWindow.cs` (`NotifyIcon`, `To tray`) | Tray icon & context menu created; `NotifyIcon` steals `Process.MainWindowHandle` | Test minimize-to-tray & restore interactively; fix `MainWindowHandle` ordering |
| Settings & diagnostics | **IMPLEMENTED BUT UNVERIFIED** | `app/MainWindow.cs` (`Export diagnostics`, `DiagnosticText`) | Code verified; live diagnostics box renders telemetry | Interactive `Export diagnostics` file save test |
| Application startup & shutdown | **PARTIALLY IMPLEMENTED** | `app/DesktopProgram.cs`, `app/WorkerHost.cs`, `app/MainWindow.cs` | `--smoke-test` exit `0`; `OnClosing` disposes worker/manager | Add single-instance lock; verify hung-driver forced termination UX |
| Executable packaging & installer | **PARTIALLY IMPLEMENTED** | `scripts/package.ps1`, `installer/Setup.cs`, `dist/` | Self-contained ZIP & Setup `--test-install` PASS (`278` files) | Fix `Uninstall.exe --test-uninstall` self-delete lock; rebuild `dist/` after `src/Program.cs` edit |

---

## 7. Physical Hardware Validation Results

**Discovered Active Hardware (2026-12-09):**
1. `Headphones (realme Buds N1)` — `{0.0.0.00000000}.{22067d86-dba1-45e8-a72f-e66faeba59e3}` (`BTHENUM`, Default Console/Multimedia/Communications, `44100 Hz` in `--list`, negotiated `48000 Hz` in `--play`).
2. `Speaker (Realtek(R) Audio)` — `{0.0.0.00000000}.{a022b902-7ab5-430d-acfe-1617ddd97e68}` (`INTELAUDIO`, `48000 Hz`).

| Test | API Result | Physical / Human Observation | Notes |
|---|---|---|---|
| Individual Realtek (`--play ... --seconds 3 --allow-single`) | **PASS** (Exit `0`, 144,000 frames, `Stop S_OK`) | Not separately polled (user previously confirmed + live pair confirmed) | `startup-empty=1`, `later-empty-while-feeding=0` |
| Individual Realme (`--play ... --seconds 3 --allow-single`) | **PASS** (Exit `0`, 144,000 frames, `Stop S_OK`) | Not separately polled | `startup-empty=0`, `later-empty-while-feeding=0` |
| Simultaneous Pair (`--play realtek,realme --seconds 3`) | **PASS** (Exit `0`, `2/2` streams, `Stop S_OK`) | Not separately polled | Intermittent Phase 1 silence did not recur at API level |
| Live System Audio (`OmniAudio.Desktop.exe`, Realme -> Realtek) | **PASS** (2 active engines observed) | **PASS:** User confirmed simultaneous audio on both Realme Buds N1 and laptop speakers | Acoustic synchronization **UNMEASURED** |
| Disconnect / Reconnect During Live GUI Routing | **PASS** (observed in GUI) | **PASS:** User confirmed audio recovered on reconnect | Contrasts with prior CLI `reconnect-live-retest.txt` (`Exit=3`) |
| Individual Mute in GUI | **FAIL (UX/Multi-Instance)** | **FAIL:** User could check/uncheck Mute, but device did not mute | Caused by 2 simultaneous active engines + editable `Direct source` Mute cell |
| Repeated Start/Stop (`--route`, 3 x 2s, silent source) | **API=FAIL (Exit `3`)** | N/A (silent source) | Clean exit in `~2.25s`, no hang/leak; `RouteCommand` treats `captured=0` as FAIL |
| USB / Wired / HDMI / Two-Bluetooth / Multi-hour soak | **NOT TESTED** | **NOT TESTED** | Hardware not connected / outside assessment window |

---

## 8. UI Screenshots and Observations

Screenshots captured from `build\desktop\OmniAudio.Desktop.exe` via `PrintWindow`:

- Light Theme (`1120x820`): [ui-light-default.png](file:///D:/OmniAudio/reports/evidence/assessment/ui-light-default.png)
- Dark Theme (`1120x820`): [ui-dark-default.png](file:///D:/OmniAudio/reports/evidence/assessment/ui-dark-default.png)
- Dark Theme at Minimum Size (`900x650`): [ui-dark-minsize-900x650.png](file:///D:/OmniAudio/reports/evidence/assessment/ui-dark-minsize-900x650.png)

**Visual & UX Defects Observed:**
1. **Dark Theme Row Contrast Failure (`ui-dark-default.png`):** Row 2 (`Speaker (Realtek(R) Audio)`) renders dark text (`#1E2832`) on a dark row (`#1E2228`), making it nearly unreadable.
2. **Clipped Button Borders (`ui-light-default.png`, `ui-dark-default.png`):** `Start routing`, `Pause`, and `Stop` bottom borders are clipped because `actions` row height is fixed at `40 px` with `Padding(0,4,0,0)` and `33 px` buttons.
3. **Minimum-Size Layout Overflow (`ui-dark-minsize-900x650.png`):** At `900x650`, the `Application` ComboBox overflows/clips its dropdown button on the right, and `DataGridView` headers (`Route`, `Volume %`, `Delay ms`) wrap and clip vertically.
4. **Dark Theme Native Controls:** `DropDownList` ComboBoxes and disabled buttons (`Pause`, `Stop`) retain light backgrounds or low-contrast dark text in dark mode.
5. **Onboarding Friction:** User initially clicked `Start routing` without checking any `Route` box (`Start failed: Select one to eight forwarded outputs`), as the `Direct source` row is highlighted blue and its `Mute`/`Volume %`/`Delay ms` cells remain editable.

---

## 9. Confirmed Bugs and Suspected Risks

### Confirmed Bugs
- **P1 High — No Single-Instance Guard (`app/DesktopProgram.cs`):** Allows multiple UI + `--engine` instances to route to the same endpoints simultaneously, breaking user expectations for Mute/Stop.
- **P1 High — Dark Theme Per-Row ForeColor Not Updated (`app/MainWindow.cs:295-305`):** `SetTheme()` skips per-row `DefaultCellStyle.ForeColor`, causing unreadable dark-on-dark text.
- **P1 High — `Direct source` Row Cells Left Editable (`app/MainWindow.cs:170`):** Only `Cells[0]` is `ReadOnly`; `Volume %`, `Mute`, and `Delay ms` can be edited on the direct source with no effect.
- **P1 High — `Uninstall.exe --test-uninstall` Fails In-Place (`installer/Setup.cs:25,130`):** Attempts `Directory.Delete` on its own running directory without copying to `%TEMP%` (unlike interactive uninstall).
- **P2 Medium — Button & Minimum-Size Layout Clipping (`app/MainWindow.cs:49,55,62-81`):** `40 px` action row clips button bottom borders; `900x650` clips `Application` dropdown and grid headers.
- **P2 Medium — `RouteCommand` Exits `3` on Silent Source (`src/RouteCommand.cs:47`):** Requires `CapturedFrames > 0`, failing valid routing sessions when the source is momentarily silent.
- **P2 Medium — `NotifyIcon` Steals `MainWindowHandle` (`app/MainWindow.cs:30`):** Field-initialized `NotifyIcon` creates a hidden window before the `Form`, causing `Process.MainWindowHandle` / `CloseMainWindow()` to target the hidden tray window.
- **P3 Low — Documentation & Packaging Drift (`README.md`, `docs/`, `dist/`):** Docs still claim Phase 0/1 only; `src/Program.cs` was modified after `dist/` was built.

### Suspected Risks
- **P1 High — Unexplained Historical Intermittent Silence:** Cause of Phase 1 single-output silence and `reconnect-live-retest.txt` (`Exit=3`) remains unconfirmed; driver/Bluetooth transport state transitions may still fail silently under certain conditions.
- **P2 Medium — Empty Outputs on Default Device Switch (`src/LiveRouter.cs:136-155`):** If `SourceId == null` ("Follow default") and Windows switches default to the sole selected output, `Reconcile()` stops that output and leaves `LiveRouter` capturing to `0` outputs until `MainWindow.Tick()` catches `ArgumentException` (CLI `--route` has no such stop).
- **P2 Medium — Hung Native Driver / COM Call:** Deadlines (`WaitOne`, `Join(3000/12000)`) cannot abort a stuck kernel/driver COM call; `WorkerBridge.Dispose()` mitigates this via `process.Kill(true)` in the desktop app, whereas CLI `--route` / `--play` run in-process.
- **P3 Low — `StereoQueue` Integer Overflow Guard:** `capacity` is bounded to `192,000` frames (`48000 * 4`), and `written`/`read` are `long`, so wraparound is safe for continuous multi-year runs, though `Count` casts `(int)(written - read)` safely within `capacity`.

---

## 10. Performance Observations

- **CLI `--route` (5s, silent source):** `0.219 s` total CPU time at `t=3s`, `34.3 MB` working set.
- **Desktop GUI (`OmniAudio.Desktop.exe`):** `~71–84 MB` working set per UI process; `~48–50 MB` per `--engine` child worker process.
- **Latency & Clock Telemetry:** `LiveProcessor` enforces an `80 ms` (`3840` frames) jitter reserve plus `100 ms` WASAPI shared buffers; `IAudioClock` `clockPpm` readings fluctuated between `-102.15` and `+216.03 ppm` over 1-second windows (expected API jitter, not acoustic drift).

---

## 11. Missing Features

- **Equalizer** (explicitly unimplemented per `docs/KNOWN_LIMITATIONS.md`).
- **Acoustic synchronization measurement & automatic delay calibration** (no microphone/loopback cross-correlation).
- **Silent virtual sink / source muting** (requires a signed virtual audio driver; explicitly out of current user-mode scope).
- **Per-tab / per-session audio isolation** (current `VAD\Process_Loopback` filters by process tree only).
- **Code signing** (binaries and installer are unsigned).

---

## 12. Prioritized Recommendations for Codex

1. **[P1] Add Single-Instance Guard (`app/DesktopProgram.cs`):** Use a per-user named `Mutex` so launching `OmniAudio.Desktop.exe` when already running focuses the existing window instead of spawning competing audio engines.
2. **[P1] Fix Dark Theme Grid Row Colors (`app/MainWindow.cs`):** Call `UpdateSourceRows()` inside `SetTheme()` (and restyle `ComboBox`/disabled buttons or use owner-draw/flat styling).
3. **[P1] Lock Non-Applicable Cells on `Direct source` Row (`app/MainWindow.cs`):** Set `ReadOnly = true` on `Volume %`, `Mute`, and `Delay ms` when `isSource` is true, and visually indicate why.
4. **[P1] Investigate Reconnect & Intermittent Silence:** Reconcile why CLI `reconnect-live-retest.txt` stayed in `Recovering` (`Selected endpoint is not active`) while GUI recovered, and add a dedicated `Endpoint` state transition log.
5. **[P2] Fix Layout Clipping & `NotifyIcon` Ordering (`app/MainWindow.cs`):** Increase `actions` row height from `40` to `46–48 px`, allow `FlowLayoutPanel` wrapping or compact `ComboBox` widths at `900x650`, and initialize `tray.Visible = true` in `Load`/`Shown`.
6. **[P2] Fix `Uninstall.exe --test-uninstall` (`installer/Setup.cs`) & `RouteCommand` Silent-Source Exit (`src/RouteCommand.cs`):** Copy to `%TEMP%` for `--test-uninstall` or document external invocation; distinguish `captured=0` silence from stream failure in `RouteCommand`.
7. **[P3] Sync Docs & Rebuild `dist/`:** Update `README.md`, `docs/ROADMAP.md`, `docs/PROJECT_OVERVIEW.md`, `docs/ARCHITECTURE.md`, and `PROJECT_STATUS.md`, then re-run `scripts/package.ps1`.

---

## 13. Exact Development Checkpoint for Codex to Resume

Codex should resume from:
- **`PROJECT_STATUS.md` Next Actions #1–3** (lines 44–48):
  - `reports/evidence/application/reconnect-live-retest.txt` has **finished** (`2026-12-09T10:33:57+05:30`, `Exit=3`, `API=FAIL`), though `PROJECT_STATUS.md` still states it is running.
  - `src/Program.cs` was last modified at `2026-12-09T10:28:16+05:30` (after `dist/` was packaged at `10:25:09`), so `dist/` needs repackaging after fixing the P1/P2 findings above.

---

## 14. Final Git Status

```text
?? .gitignore
?? AGENTS.md
?? NuGet.Config
?? OmniAudio.csproj
?? PROJECT_STATUS.md
?? README.md
?? app/
?? assets/
?? docs/
?? global.json
?? installer/
?? reports/
?? scripts/
?? src/
```
*(No commits exist on `main`; all repository files remain untracked, matching the initial state.)*

---

## 15. Confirmation of Source Integrity

Confirmed: **zero application source files (`src/`, `app/`, `installer/`, `scripts/`, `AGENTS.md`, `PROJECT_STATUS.md`, `README.md`, `docs/`, or prior `reports/`) were modified** during this independent assessment. Only build outputs (`build/`), temporary test artifacts (cleaned up), assessment UI screenshots (`reports/evidence/assessment/`), and this report (`reports/INDEPENDENT_PROJECT_ASSESSMENT.md`) were created.
