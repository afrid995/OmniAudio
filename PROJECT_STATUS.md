# OmniAudio project status

Updated 9 December 2026. v0.3.0 UI/UX Transformation implemented on `feature/v0.3.0-ui-transformation`.

## Completed
- Phase 0/0.1 native audio probe and physical feasibility evidence.
- Phase 1 immutable endpoint management, native notifications and .NET 10 local SDK.
- Live endpoint loopback and process-tree capture; bounded stereo queues, Windows
  shared-mode conversion, independent render workers, gain/mute/delay, 3-band biquad EQ,
  bounded `±1000 ppm` drift servo, and microphone chirp calibration (`--calibrate`).
- **v0.3.0 WPF UI/UX Transformation & Performance Optimization:** Six workspaces
  (`Overview`, `Devices`, `Audio`, `Profiles`, `Diagnostics`, `Settings`), Unslop-aligned
  graphite design system, `System`/`Light`/`Dark` themes, real `CapturePeak` meter,
  `Direct source` isolation, keyboard shortcuts (`Ctrl+1`..`Ctrl+6`, `Ctrl+R`, `Ctrl+P`,
  `Ctrl+M`), enhanced system tray menu, and `RenderMode.SoftwareOnly` + adaptive timer
  optimization (reducing UI working set from `282.6 MB` to `133.8 MB` and private bytes
  from `210.3 MB` to `62.8 MB` idle).
- Self-contained `win-x64` release ZIP (`dist/OmniAudio-0.3.0-win-x64.zip`) and per-user
  installer/uninstaller (`dist/OmniAudio-Setup-0.3.0.exe`).

## Validation and issues
- Framework and .NET 10 checks pass (`972,993` core assertions, `20` live DSP/EQ/calibration
  checks, `23` endpoint-manager assertions). Desktop `--self-test` (profile, preferences,
  and `MainViewModel` state/clamping/direct-source/master-mute/enable-disable checks) and
  `--smoke-test` pass. Isolated `Setup-0.3.0 --test-install` and `Uninstall --test-uninstall`
  pass (`exit=0`, `remaining=False`).
- Physical manual validation on `Realtek` + `realme Buds N1` passed `27/34` items initially;
  all `7` previously failed items (`Light`, `Dark`, `System default` themes, `Forwarded output`
  toggle, `Forwarded master` volume, `Mute forwarded`, and `Tray master mute`) were
  fixed, re-tested on the optimized `v0.3.0` build, and confirmed **PASS** by the user
  (`34/34` manual checks passed).
- Historical Option B empirical blocker (`INCLUDE_MUTED_PEAK=0.0000`), Phase 1
  intermittent silence, and CLI `reconnect-live-retest.txt` (`Exit=3`) remain preserved.
- Remaining release gates (`NOT TESTED`): code signing, clean-VM installation, multi-hour
  soak, assistive-technology review, and USB/wired/HDMI/two-Bluetooth hardware.

## Next actions
1. Await explicit user authorization before committing, pushing, merging, or publishing
   the `v0.3.0` release on `feature/v0.3.0-ui-transformation`.
2. Address remaining external release gates before any public production certification.
