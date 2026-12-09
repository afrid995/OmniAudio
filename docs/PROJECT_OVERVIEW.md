# Project overview

OmniAudio is a universal multi-output Windows audio routing application, not a Bluetooth-only tool. It targets Windows-recognized speakers, wired headphones, Bluetooth, USB, and display outputs where hardware and drivers permit independent playback.

## Implemented System (v0.2.0)

- **Endpoint Management:** An owning MTA `EndpointManager` maintains immutable `EndpointSnapshot` state via `IMMNotificationClient` and 5-second reconciliation.
- **Live Audio Engine:** `LiveRouter` captures shared-mode endpoint loopback (or `VAD\Process_Loopback` for a selected process tree), fans out frames to bounded per-output `StereoQueue` buffers, and renders via independent MTA `LiveOutput` threads with 3-band EQ, delay (`0–2000 ms`), gain/mute, and bounded `±1000 ppm` drift compensation.
- **Desktop Application:** A Windows Forms UI (`OmniAudio.Desktop.exe`) isolates the audio engine in a child `--engine` process over a same-user named pipe, enforces single-instance UI and exclusive engine ownership, supports light/dark themes, tray minimization, local profiles, diagnostics export, and microphone-based acoustic delay calibration.
- **Packaging:** Self-contained `win-x64` portable ZIP and per-user installer/uninstaller (`dist/`).

## Architectural Boundary

User-mode loopback cannot silence or intercept the original capture source's direct Windows output. OmniAudio keeps the source directly audible, locks `Route`/`Volume`/`Mute`/`Delay`/`EQ` on the `Direct source` row to prevent feedback, and applies processing only to forwarded outputs. Introducing silent source interception would require a signed virtual audio driver (not authorized or included).
