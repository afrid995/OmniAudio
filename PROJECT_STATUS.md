# OmniAudio project status

Updated 9 December 2026. v0.5.0 Distribution & Community implemented on `feature/v0.5.0-distribution-community` (branched from `feature/v0.4.0-convenience-stability`; `v0.3.0` remains the latest published GitHub pre-release on `main`).

## Completed
- Phase 0/0.1 native audio probe and physical feasibility evidence.
- Phase 1 immutable endpoint management, native notifications and .NET 10 local SDK.
- Live endpoint loopback and process-tree capture; bounded stereo queues, Windows
  shared-mode conversion, independent render workers, gain/mute/delay, 3-band biquad EQ,
  bounded `±1000 ppm` drift servo, and microphone chirp calibration (`--calibrate`).
- **v0.3.0 WPF UI/UX Transformation & Performance Optimization:** Six workspaces,
  Unslop-aligned design system, `System`/`Light`/`Dark` themes, `RenderMode.SoftwareOnly`.
- **v0.4.0 Convenience, Stability & Performance:** Native Win32 `RegisterHotKey` global
  shortcuts, compact `MiniPlayerWindow` (with `SetAlwaysOnTop` & theme tracking), adaptive
  polling, and `scripts/stability-test.ps1` (including `-NonSilent` mode).
- **v0.5.0 Distribution & Community:**
  - GitHub Actions workflows (`.github/workflows/ci.yml`, `release.yml`, `pages.yml`).
  - SHA-256 verified GitHub Releases update checker (`app/UpdateChecker.cs`) in **Settings**
    (manual by default; SemVer 2.0.0 parsing, stable/pre-release filter, timeout, offline-safe).
  - Original branding assets (`assets/omniaudio-logo.svg`, multi-res `assets/OmniAudio.ico`,
    `omniaudio-mark-256.png`, `omniaudio-social-preview.png`).
  - Responsive static website (`docs/site/`) for `https://afrid995.github.io/OmniAudio/`.
  - `CONTRIBUTING.md`, `SECURITY.md`, `.github/ISSUE_TEMPLATE/`, `.github/PULL_REQUEST_TEMPLATE.md`,
    updated `README.md`, `CHANGELOG.md`, `docs/USER_GUIDE.md`, and `reports/V0_5_0_DISTRIBUTION_REPORT.md`.
- Self-contained `win-x64` release ZIP (`dist/OmniAudio-0.5.0-win-x64.zip`) and per-user
  installer/uninstaller (`dist/OmniAudio-Setup-0.5.0.exe`).

## Validation and issues
- Framework and .NET 10 checks pass (`972,993` core assertions, `20` live DSP/EQ/calibration
  checks, `23` endpoint-manager assertions). Desktop `--self-test` (profile, preferences,
  hotkey validation/conflict, mini-player sync/clamping, and `MainViewModel` checks) and
  `--smoke-test` pass. Isolated `Setup-0.4.0 --test-install` and `Uninstall --test-uninstall`
  pass (`exit=0`, `remaining=False`).
- `scripts/stability-test.ps1` passes: UI Idle (+10s) `134.8 MB` WS / `63.4 MB` Private (`0.031 s`
  CPU over 5s), Minimized (+5s) `134.8 MB` WS / `63.4 MB` Private (`0.016 s` CPU over 5s, `664`
  handles constant), `5/5` rapid 2s `--route` start/stop cycles (`exit=0`), `30s` silent routing,
  and `30s` non-silent routing (`-34 dBFS` 440 Hz tone: `nonzero=2,905,868`, `peak=0.0200`,
  `frames=1,410,240`, `dropped=0`, `starved=0`, `WS=35.6->36.1 MB`, `SIGNAL=DETECTED`).
- Manual user validation passed `21/23` checks (`Global shortcuts` 9/9, `Stability` 5/5 including
  `Simultaneous audible playback`, `Bluetooth disconnect/reconnect`, and `Windows sleep/wake`).
  The 2 failed mini-player checks (`Always-on-top`, `Light/Dark/System themes`) were fixed in
  `MiniPlayerWindow` and verified in `--self-test`, awaiting user re-confirmation.
- Remaining release gates (`NOT TESTED`): 30-minute/8-hour unattended non-silent soaks
  (`.\scripts\stability-test.ps1 -ContinuousSeconds 1800 -NonSilent`), code signing, clean-VM
  installation, assistive-technology review, and USB/wired/HDMI/two-Bluetooth hardware.

## Next actions
1. User re-confirmation of the 2 fixed mini-player items (`Always-on-top` and `Light/Dark/System themes`)
   and optional 30-minute (`-ContinuousSeconds 1800 -NonSilent`) or 8-hour soak run.
2. Await explicit user authorization before committing, pushing, merging, or publishing
   the `v0.4.0` release.
3. Address remaining external release gates before any public production certification.
