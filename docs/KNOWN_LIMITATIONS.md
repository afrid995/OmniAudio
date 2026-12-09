# Known limitations and release gates

Version 0.2.0 is a validation build, not yet a production-readiness certification.

- Original source audio stays audible and bypasses forwarded-stream controls. User-mode
  loopback cannot silently intercept all application output or create a virtual sink.
- Windows shared-mode format conversion produces canonical stereo 48 kHz float audio.
  Multichannel content is downmixed/upmixed by Windows; bit-perfect/surround preservation
  and exclusive/offloaded/protected streams are not promised.
- Forwarding adds an 80 ms target jitter reserve plus engine/driver/transport buffering.
  Adjustable delay and drift correction stabilize queues; optional microphone-based
  chirp calibration (`--calibrate` / `Calibrate delay`) estimates relative acoustic
  offset only when an active default microphone and sufficient SNR (`>= 4.0`) exist.
  Bluetooth and Miracast may have large variable delays.
- Independent 3-band software EQ (`Bass 120 Hz`, `Mid 1 kHz`, `Treble 6 kHz`, `±12 dB`)
  applies only to forwarded outputs, not the direct source.
- Source/default transitions deliberately stop and restart forwarding; no gapless claim.
  Pause discards old captured audio and resumes current audio after rebuffering.
- Device-clock ppm is noisy over short intervals. Starvation during source silence is
  not an acoustic underrun counter. A full output queue drops new capture packets;
  the consumer subsequently resynchronizes to bounded latency.
- The desktop isolates audio in a private child process and terminates it after IPC
  timeouts. Forced termination is not verified graceful COM cleanup. The diagnostic
  CLI is not process-isolated and should not be used with known-hanging drivers.
- Process filtering requires Windows process-loopback support (documented build 20348+).
  It includes a process tree, not individual tabs/sessions. It does not redirect or
  mute the application's original output. Protected content/security are respected.
- No code-signing certificate is available; installer and binaries are unsigned.
  Clean-VM installation, assistive-technology review, many-hour stress, USB/wired/HDMI/
  two-Bluetooth coverage and physical acoustic measurements remain release gates.
- Historical earbuds-only and Samsung-silent observations remain recorded with cause
  UNKNOWN. Later successful tests do not demonstrate those issues are resolved.

See PROJECT_STATUS.md and the application validation report for exact current results.
