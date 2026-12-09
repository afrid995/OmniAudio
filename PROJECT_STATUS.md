# OmniAudio project status

Updated 9 December 2026. End-to-end development authorized; no commits/pushes/publishing.

## Completed
- Phase 0/0.1 native audio probe and physical feasibility evidence.
- Phase 1 immutable endpoint management, native notifications and .NET 10 local SDK.
- Realtek + Realme and Realtek + Samsung Miracast audible pairs confirmed historically.
- Live endpoint loopback and process-tree capture; bounded stereo queues, Windows
  shared-mode conversion, independent render workers, gain/mute/delay, 3-band biquad EQ,
  and bounded `±1000 ppm` drift servo.
- Evidence-based acoustic chirp delay calibration (`--calibrate` / UI `Calibrate delay`)
  using default microphone cross-correlation with SNR gating.
- Dynamic output changes, default source tracking, invalidation retries, and explicit
  silent-source vs failure reporting (`RouteCommand` `SIGNAL=SILENT_SOURCE`).
- Process-isolated desktop worker (`--engine`) with per-user single-instance UI guard,
  exclusive engine mutex, orphan-worker cleanup, and same-user named-pipe IPC.
- Native Windows Forms UI with fixed dark-theme contrast, `900x650` layout responsiveness,
  clamped live cell edits, tray lifecycle, local profiles, and diagnostics export.
- Self-contained x64 release ZIP (`dist/OmniAudio-0.2.0-win-x64.zip`) and per-user
  installer/uninstaller (`dist/OmniAudio-Setup-0.2.0.exe`), including fixed in-place
  `Uninstall.exe --test-uninstall`.

## Validation and issues
- Framework and .NET 10 checks pass (`972,993` core assertions, `20` live DSP/EQ/calibration
  checks, `23` endpoint-manager assertions). Desktop `--self-test` (including EQ profile
  roundtrip and out-of-range rejection) and `--smoke-test` pass.
- Physical validation on `Speaker (Realtek(R) Audio)` + `Headphones (realme Buds N1)`:
  user-confirmed simultaneous live routing, reconnect recovery, and live `150%` volume
  clamping fix. CLI `--calibrate` measured `Realtek` (`569.8 ms`, SNR `49.87`) and
  `Realme` (`574.0 ms`, SNR `53.55`), recommending `4 ms` delay on Realtek.
- Historical unexplained Phase 1 single-output silence and prior CLI `reconnect-live-retest.txt`
  (`Exit=3`, `Selected endpoint is not active`) remain preserved in evidence.
- Remaining release gates (`NOT TESTED`): clean-VM installation, code signing, many-hour
  soak test, full assistive-technology review, and USB/wired/HDMI/two-Bluetooth hardware.
  Do not label production-certified while these gates remain open.

## Next actions
1. Finalized scope confirmed (9 December 2026): driverless user-mode system-wide
   audio routing with accepted direct-source limitation. Option A (virtual audio
   driver) was cancelled prior to driver installation, and Option B (many-to-many
   per-application routing) was discontinued after empirical validation showed
   `VAD\Process_Loopback` (`INCLUDE_TARGET_PROCESS_TREE`) captures `peak=0.0000`
   (`nonzero=0`) when `ISimpleAudioVolume::SetMute(true)` is set (historical
   evidence preserved).
2. Maintain `dist/` artifacts and `reports/PRODUCTION_READINESS_REPORT.md` as the
   finalized `0.2.0` validation baseline; external release gates (code signing,
   clean-VM install, multi-hour soak, expanded hardware matrix) remain open.
