# Roadmap

## Completed scope

- **Phase 0:** Native Windows endpoint enumeration and independent bounded WASAPI tone streams (`OmniAudio.Probe.exe`).
- **Phase 0.1:** Windows/individual/simultaneous audible baseline on Realtek + Samsung Miracast and Realtek + Realme, endpoint mapping, and timing diagnostics.
- **Phase 1:** Endpoint identity/state/default-role tracking, `IMMNotificationClient` notifications, thread-safe immutable snapshots, COM ownership, and `.NET 10` production stack selection.
- **Phase 2:** Live endpoint loopback and Windows process-tree capture (`VAD\Process_Loopback`), bounded SPSC `StereoQueue`, canonical 48 kHz float32 shared-mode conversion, independent render workers, gain/mute/delay, 3-band biquad EQ, and `±1000 ppm` drift servo.
- **Phase 3:** Process-isolated desktop audio worker (`--engine` named-pipe IPC), per-user single-instance UI guard, native Windows Forms UI, system tray, light/dark themes, local profile persistence, diagnostics export, and microphone-based acoustic chirp delay calibration.
- **Phase 4:** Self-contained `win-x64` release ZIP, per-user installer/uninstaller (`Setup.cs`), SHA-256 checksums, and isolated install/uninstall verification.

## Remaining release gates (requiring separate hardware/environment/approval)

1. Extended multi-hour continuous playback soak testing and unexplained historical intermittent-silence root-cause closure.
2. Hardware matrix expansion: USB audio, wired headphones, verified HDMI audio, and two simultaneous Bluetooth outputs (`NOT TESTED`).
3. Clean-VM installation testing and full assistive-technology (screen-reader) audit.
4. Code-signing certificate and distribution license selection before any public release.
5. Concurrent many-to-many per-application routing and virtual audio drivers are **out of scope / discontinued** under the finalized user-mode architecture.
