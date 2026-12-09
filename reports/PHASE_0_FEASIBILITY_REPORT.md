# OmniAudio — Phase 0 feasibility report

**Date:** 8 December 2026 (Asia/Calcutta)  
**Project:** A Universal Multi-Device Audio Routing and Synchronization System  
**Tagline:** One Source. Multiple Outputs.

## 1. Outcome

Delivered a buildable, executable Windows console probe, automated checks, primary-source
research, an architecture/stack evaluation, hardware validation instructions and a new
local Git repository. The application enumerates real render endpoints and opens independent
WASAPI shared streams for explicit selections.

**Software/API feasibility: demonstrated for the two active endpoint streams on this host.**
**Audible two-physical-device feasibility: NOT ACHIEVED in the observed test.**
The user heard the tone from the Realtek laptop speaker and did not hear it from the
Samsung TV, which the user identified as `Digital Output ()`. Both streams nevertheless
reported successful initialization, submission, drain and Stop. This distinction is the
central result, not an incidental caveat. Synchronization is not implemented or measured.

Phase 0 software and documentation work is complete; the physical compatibility gate
remains open. No Phase 1 feature was implemented.

## 2. Environment inspection

[Raw environment evidence](evidence/environment.txt).

- OS from Win32_OperatingSystem: **Microsoft Windows 11 Home Single Language**, x64,
  version 10.0.26300. Registry: display version 26H2, build 26300, UBR 9974,
  EditionID CoreSingleLanguage. The registry ProductName initially said Windows 10;
  the report uses the actual CIM caption and preserves the numeric build.
- Audio services: Audiosrv and AudioEndpointBuilder both Running.
- Git: 2.50.0.windows.2.
- C# compiler: installed Framework64 v4.0.30319 `csc.exe`, version 14.8.10001.0,
  supporting C# 5. Framework registry Version 4.8.10008, Release 534296.
- Modern .NET SDK: none found on PATH or in the checked standard .NET locations.
  `dotnet --list-sdks` could not run because dotnet was not found. This does not prove
  that no private toolchain exists elsewhere on the disk.
- C/C++: MinGW.org GCC 6.3.0-1 installed at C:\MinGW\bin; target mingw32 (32-bit).
  No audioclient.h found in that distribution. No cl or CMake on PATH;
  `vswhere -all` returned an empty installation inventory.
- Windows SDK include directories: 10.0.22621.0 and 10.0.26100.0. SDK headers were
  used to verify COM identifiers; they do not by themselves provide a current C++ compiler.
- Rust: rustc/cargo not found on PATH or in the checked standard Cargo bin location.
- Python: C:\Program Files\Python312\python.exe; used for an SDK IID consistency check,
  not required to build or run the application.
- Sound-device inventory includes Realtek, NVIDIA HD Audio, NVIDIA Virtual Audio,
  Intel Smart Sound digital microphones and Intel Smart Sound Bluetooth audio.
  Device-class presence does not establish an active output or two independent speakers.

Initial sandbox checks could not query CIM/services reliably and could not launch the
old MinGW binary. Read-only unsandboxed checks resolved those observations; they are
not classified as missing Windows services or a broken host compiler. Direct script
execution also failed the sandbox's AuthorizationManager check. Build scripts ran in
a child PowerShell with process-only execution-policy bypass; no persistent policy changed.

**Missing prerequisites:** none for the delivered Framework probe. A current .NET SDK
or x64 C++/Rust build toolchain would be required for the corresponding future stack.
Connected Bluetooth/USB/wired hardware and a working, mapped second acoustic output
are missing for the requested physical validation coverage. Nothing was installed.

## 3. Research findings and existing solutions

Full supporting links and comparisons are in [Technical Research](../docs/TECHNICAL_RESEARCH.md).

- MMDevice/WASAPI provide the necessary user-mode discovery and independent render
  paths; a driver is not necessary for Phase 0.
- Shared mode is the appropriate first experiment. Exclusive access complicates
  coexistence and does not create synchronization across hardware clocks.
- Endpoint loopback can provide a later source; it is scoped to a render mix and needs
  feedback prevention. Sessions, process capture and routing policy are different concerns.
- Format conversion, fixed delay and adaptive clock correction solve different problems.
  Near-simultaneous Start calls do not establish aligned audible output.
- Windows Shared Audio now exists for compatible Bluetooth LE configurations; OmniAudio
  must differentiate through mixed-device support and usability rather than ignoring it.
- Voicemeeter and VAC already provide substantial virtual routing functionality.
  Audio Router and EarTrumpet address application routing/control with distinct limitations.
  AudioHQ is close open-source prior art with advertised drift-compensated mirroring.
- Licensing was reviewed at the product/repository level; no third-party code was copied.
  In particular, current EarTrumpet license text includes exclusions alongside MIT text.

Sources include [Microsoft WASAPI documentation](https://learn.microsoft.com/windows/win32/coreaudio/wasapi),
[loopback documentation](https://learn.microsoft.com/en-gb/windows/win32/coreaudio/loopback-recording),
[NAudio](https://github.com/naudio/NAudio), [PortAudio](https://github.com/PortAudio/portaudio),
[RtAudio](https://github.com/thestk/rtaudio), and the vendor/upstream links in the research file.

## 4. Recommended stack and architecture

Selected **C# 5, installed .NET Framework 4.x, x64 console, direct MMDevice/WASAPI COM**
for Phase 0. This exercises native Windows functionality with explicit HRESULTs and
no package downloads or installation. Short precomputed signals and event-driven
streams have limited processing requirements. C++, Rust and hybrid designs were
evaluated before this decision; they remain possible later engines, not untested
performance claims. The probe is managed code using native APIs, not a C++ binary.

[Technology evaluation](../docs/TECHNOLOGY_EVALUATION.md) compares API access, memory,
real-time behavior, latency, debugging, maintainability, portability, deployment and
licensing. [Architecture](../docs/ARCHITECTURE.md) distinguishes the implemented thread
per endpoint design from a proposed capture/queue/resample/delay/render system.

## 5. Prototype details

- Enumerates all render endpoint states and prints friendly names plus opaque IDs.
- Accepts two to eight distinct active indexes; interactive selection uses one snapshot.
  Explicit `--allow-single` supports troubleshooting without pretending to test a pair.
- Generates 440 Hz at 0.02 peak (about -34 dBFS), with 20 ms fades; default three seconds,
  permitted range 1–10 seconds. No file input was needed because generation satisfies
  the feasibility requirement.
- Negotiates each mix format, precomputes each signal, prefills and coordinates worker
  starts. Uses event-driven shared streams, padding checks and checked buffer operations.
- Reports per-device initialization/playback/stop failures; healthy workers are independent.
  Stops/drains normally, supports Ctrl+C, and explicitly releases COM/format/event resources.
- `--list` reads current endpoint master volume/mute for diagnosis. No setter is called.
- Supported format bounds: PCM16/24/32 and float32, 8–192 kHz, one to eight channels.
  Extensible valid-bit packing is handled. Unsupported formats fail explicitly.

## 6. Build and automated verification

[Build log](evidence/build.txt), [automated checks](evidence/automated-tests.txt),
[SDK IID verification](evidence/sdk-interop-check.txt).

Commands:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\test.ps1
.\build\OmniAudio.Probe.exe --list
.\build\OmniAudio.Probe.exe --play 14,22 --seconds 3
```

- x64 optimized build: **PASS**, warning level 4, warnings treated as errors.
- Offline signal/format/selection suite: **PASS**, 972,943 assertions. This large count
  includes per-sample checks; it is not that many independent test scenarios.
- Covered: active/duplicate/inactive/out-of-range selections, PCM16/24/32 at 44.1/48 kHz,
  channel equality, amplitude, fades, float finiteness, 440 Hz frequency, extensible
  PCM24-in-32 packing, invalid format rejection, duration bounds and PROPVARIANT size.
- Help and four malformed CLI cases: **PASS**, expected exit codes verified.
- Seven interop IIDs compared against installed SDK headers: **PASS**.
- Actual inactive endpoint selection (`--play 14,13`): rejected with exit **2** before
  playback. [Evidence](evidence/inactive-endpoint-rejection.txt).
- Initial collection IID typo caused E_NOINTERFACE; fixed against the SDK and actual
  enumeration rerun successfully. [Initial failure retained](evidence/initial-enumeration-failure.txt).
- Initial test harness stopped on expected native stderr; fixed and the full suite rerun.
- Final read-only diagnostic addition rebuilt and passed tests. Playback evidence predates
  only that list-mode addition; the playback implementation is unchanged.

Not verified: real mid-stream unplug, stream-error isolation under forced hardware failure,
interactive Ctrl+C, driver hangs, long-duration memory behavior, protected audio,
CPU-load stress, exclusive contention, reconnect, measured acoustic latency or drift.
No mock devices were used as hardware evidence.

## 7. Actual endpoint and playback results

Full [endpoint inventory](evidence/endpoints.txt): 25 records, 2 ACTIVE, 1 UNPLUGGED,
22 NOT_PRESENT. Active IDs:

- Realtek speaker: `{0.0.0.00000000}.{a022b902-7ab5-430d-acfe-1617ddd97e68}`.
- Digital Output: `{0.0.0.00000000}.{dcfb2117-caf6-455c-bebd-343621714328}`.

The latter is user-identified as Samsung TV; transport/mapping is not independently
verified. The Realtek headphone endpoint is unplugged. Bluetooth and NVIDIA display
audio records are not present. No identified active USB output was available.

[Host playback log](evidence/playback-host-pair.txt) (unsandboxed verification):

- Both: 48 kHz stereo float32, 4,800-frame buffer, 144,000 frames submitted, Stop S_OK,
  resources released, aggregate exit **0**.
- Realtek: 291 render events, 2,891 ms measured loop duration, one empty-buffer observation
  while feeding. Digital Output: 300 events, 2,998 ms, zero such observations.
- API latency reported **0 ms** on each. These are raw driver/API readings, not measured
  acoustic latency. The duration discrepancy and empty-buffer observation are unresolved
  diagnostics; they prevent a claim of glitch-free, exact-duration or synchronized playback.
- An earlier [sandbox run](evidence/playback-active-pair.txt) also completed both streams.
  No physical confirmation is inferred separately for each run.

Human responses in this chat: user identified Samsung TV and confirmed hearing the
Realtek tone; on follow-up, explicitly answered that only the laptop was heard.
**Speaker audible: YES. TV audible: NO. Two-device audible playback: NOT ACHIEVED.**
Read-only inspection afterward: speaker scalar 0.560, Digital Output scalar 0.940,
both unmuted. Receiver volume and per-app/session state were not established.

## 8. Hardware validation status

[Detailed procedure and cases](../docs/HARDWARE_COMPATIBILITY.md).

- Speakers + Bluetooth: **NOT TESTED**.
- Wired + Bluetooth: **NOT TESTED**.
- Two Bluetooth headphones: **NOT TESTED**.
- USB + speakers: **NOT TESTED**.
- Verified HDMI + another output: **NOT TESTED**. The user-identified TV endpoint was
  attempted, but connection type is unverified and no TV tone was heard.
- Realtek + user-identified TV endpoint: API test completed; physical dual-audibility
  test **did not succeed**.

## 9. Limitations and technical risks

No system-wide capture/distribution, application routing, saved groups, hot-plug recovery,
per-output controls, drift correction, GUI or custom driver is implemented. No non-Windows
support is claimed. Native/managed calls and Windows scheduling are not hard real-time.
The current COM declarations are intentionally small but require ABI maintenance.

A thread blocked inside a driver call cannot be interrupted by managed timeout/cancellation;
the coordinator may wait indefinitely for its Join. Normal resource cleanup is observed,
not guaranteed after external termination or a hung driver. Current empty-buffer telemetry
is not a precise glitch counter. A steady sine is inadequate for exact sync measurement.

Physical outputs may share codec resources; Bluetooth profiles/controller limitations,
TV processing, sample-rate changes and independent clocks can break assumptions. Current
TV silence is unresolved. Framework is a pragmatic Phase 0 dependency, not a finalized
production runtime choice. Licensing and maintainability need release-level review before
any future external dependency or distribution.

## 10. Files created and Git status

- Root: README.md, AGENTS.md, .gitignore.
- docs/: PROJECT_OVERVIEW.md, TECHNICAL_RESEARCH.md, TECHNOLOGY_EVALUATION.md,
  ARCHITECTURE.md, ROADMAP.md, HARDWARE_COMPATIBILITY.md.
- src/: NativeAudio.cs, Program.cs, Signal.cs, SelfTests.cs.
- scripts/: build.ps1, test.ps1.
- reports/: this report and evidence logs for environment, build, automated tests,
  endpoint inventory, initial enumeration failure, two playback attempts, inactive
  selection rejection, SDK identifier verification and final repository checks.
- Generated local executable: build/OmniAudio.Probe.exe (ignored by Git).

Repository initialized on `main`; no commits, no staging, no remote, no push or publication.
All authored deliverables are untracked pending user review; build/ is ignored. A clean
initial repository does not mean an empty working-tree status after creating files.
Final status/check output is in [repository evidence](evidence/repository-checks.txt).

## 11. Phase 1 recommendation

First confirm the TV endpoint mapping and audible single-device output with the user,
then repeat the pair test. A normal Windows test sound is a useful control, followed
by the single-endpoint probe; do not silently change default devices or volume settings.
Keep the current unsuccessful physical result in the history.

After a two-device baseline and explicit Phase 1 authorization, add bounded loopback
fan-out with feedback prevention and real timing telemetry. Define measurable latency,
drift and dropout criteria before implementing synchronization or choosing a production
native/managed split. Obtain available Bluetooth/USB hardware to expand coverage.
Stop at this Phase 0 delivery until further instruction.
