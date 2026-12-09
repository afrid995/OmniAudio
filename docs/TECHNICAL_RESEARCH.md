# Technical research and existing solutions

Research date: 8 December 2026. Sources below are official documentation, vendor
material or upstream repositories. Vendor feature statements are not independent
hardware validation. No competing application was installed or executed.

## Windows APIs and constraints

**Core Audio / MMDevice.** Core Audio exposes endpoint discovery, stream rendering,
capture, sessions and volume controls. MMDevice discovers render/capture endpoints,
their IDs and states; transport differences are mediated by Windows and drivers.
An active endpoint can still be inaudible, virtual, disconnected downstream or muted
at a receiver. Notification callbacks support later hot-plug/default-device handling.
The probe enumerates all four endpoint states but plays only ACTIVE endpoints.
[MMDevice](https://learn.microsoft.com/en-us/windows/win32/coreaudio/mmdevice-api),
[endpoint notifications](https://learn.microsoft.com/en-us/windows/win32/api/mmdeviceapi/nn-mmdeviceapi-immnotificationclient).

**WASAPI shared mode.** Independent IAudioClient instances can target separate
endpoints. The Windows engine mixes shared streams. Querying each endpoint's mix
format avoids assuming identical sample rates or channel layouts. This is the right
initial coexistence model; successful activation does not establish compatibility
of all physical combinations. [WASAPI](https://learn.microsoft.com/windows/win32/coreaudio/wasapi),
[Initialize](https://learn.microsoft.com/windows/win32/api/audioclient/nf-audioclient-iaudioclient-initialize).

**Exclusive mode.** Exclusive access can block other streams, requires a supported
hardware format, and can be disallowed by user policy or an existing owner. It does
not synchronize independent devices. Shared low-period modes should be measured
before choosing exclusive access. Neither exclusive nor IAudioClient3 low-period
operation is implemented in this probe. [Exclusive-mode behavior](https://learn.microsoft.com/en-us/windows/win32/coreaudio/exclusive-mode-streams).

**Loopback.** Standard WASAPI loopback captures the mix of a selected rendering
endpoint in shared mode, without requiring a physical Stereo Mix input. It is not
a universal tap of all devices or protected/exclusive audio. Sending that captured
mix back into the source endpoint risks feedback; initial fan-out should exclude the
source. A source speaker may already play its mix, making additional output delays
asymmetric. Event-driven loopback is supported from Windows 10 1703.
[Loopback recording](https://learn.microsoft.com/en-gb/windows/win32/coreaudio/loopback-recording).

**Sessions and per-app routing.** Session APIs group streams and expose controls;
they do not alone duplicate arbitrary applications across outputs. Process-filtered
loopback offers a documented later capture path (Windows build 20348 or later), but
capturing a process is distinct from moving or silencing its original output. Default
route changes and undocumented policy interfaces are not a Phase 0 dependency.
[Audio sessions](https://learn.microsoft.com/en-us/windows/win32/coreaudio/audio-sessions),
[process-loopback sample](https://learn.microsoft.com/en-us/samples/microsoft/windows-classic-samples/applicationloopbackaudio-sample/),
[IAudioClient](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nn-audioclient-iaudioclient).

**Virtual devices.** A virtual render device could provide a stable user-selectable
input to a future router, but it introduces driver development, signing, installation,
servicing and failure risks. Microsoft's SysVAD is a driver sample, not a ready-to-ship
multi-output routing solution. A custom driver is unnecessary to generate a tone or
capture and forward a physical endpoint's shared mix. Revisit only if a proven product
requirement cannot be met in user mode. [SysVAD source](https://github.com/microsoft/Windows-driver-samples/tree/main/audio/sysvad).

## Resampling, clocks and buffering

Sample-rate conversion handles nominal format differences. Microsoft's Audio Resampler
DSP accepts PCM/float and supports sample-rate/channel conversion; it is one candidate
for future format conversion, not proof of a completed adaptive synchronization loop.
[Audio Resampler DSP](https://learn.microsoft.com/en-us/windows/win32/medfound/audioresampler).

Independent oscillators run at slightly different actual rates even when both advertise
48 kHz. Engineering example, not measurement: 100 ppm relative error accumulates
0.1 ms per second, or 60 ms in ten minutes. A one-time delay offset cannot fix that.
Future design should estimate rate error and queue occupancy and vary the resampling
ratio smoothly. IAudioClock exposes position and correlated QPC timing; position units
must be interpreted using GetFrequency, and S_FALSE identifies a less reliable reading.
These clocks still do not reveal every downstream acoustic delay.
[IAudioClock::GetPosition](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclock-getposition).

Rendering needs a bounded buffer, checked padding and release of acquired packets.
Event-driven servicing avoids arbitrary tight polling. Smaller periods reduce buffering
but reduce scheduling slack; Bluetooth/TV processing may dominate end-to-end delay.
Future stress tests need queue levels, underrun evidence and ETW/audio traces rather
than inferring quality from a return code. MMCSS can prioritize multimedia threads;
it is not a hard deadline guarantee. The probe requests 100 ms buffering and does not
use MMCSS, IAudioClock, adaptive resampling or real-time thread priorities in Phase 0.
Phase 0.1 adds read-only IAudioClock diagnostics, not clock correction.
[Rendering a stream](https://learn.microsoft.com/en-us/windows/win32/coreaudio/rendering-a-stream),
[low-latency audio](https://learn.microsoft.com/en-us/windows-hardware/drivers/audio/low-latency-audio),
[MMCSS](https://learn.microsoft.com/en-us/windows/win32/procthread/multimedia-class-scheduler-service).

## Library candidates

- **NAudio:** managed audio/COM wrappers, WASAPI playback/loopback, format conversion,
  endpoint/session utilities. MIT license. Useful for a future managed control plane;
  abstraction alone does not establish multi-device synchronization. Upstream main
  includes evolving APIs; select and pin a release before adoption. No dependency is
  added here. [Repository](https://github.com/naudio/NAudio).
- **PortAudio:** portable C stream/callback API with WASAPI and other host backends.
  Permissive MIT-style license. Good audio-I/O portability; Windows session management,
  policy and endpoint lifecycle still need Windows-specific integration. Multiple streams
  do not become a common hardware clock. Additional backend SDKs can introduce their
  own licensing/build obligations. [Repository](https://github.com/PortAudio/portaudio),
  [license](https://github.com/PortAudio/portaudio/blob/master/LICENSE.txt).
- **RtAudio:** portable C++ I/O abstraction covering WASAPI, ASIO and other platforms.
  Permissive MIT-style license. Compact interface, but not a complete system-audio router
  or drift controller; native Windows features may require backend-specific extensions.
  Multiple device support must be validated for the chosen backend and topology.
  [Repository](https://github.com/thestk/rtaudio),
  [license](https://github.com/thestk/rtaudio/blob/master/LICENSE).

## Existing solution comparison

**Windows native controls.** Windows provides endpoint and per-app volume/output
selection. Those controls alone do not establish arbitrary synchronized fan-out across
USB, analog, HDMI and Bluetooth. Microsoft's May 2026 Shared Audio announcement covers
two compatible Bluetooth LE Audio accessories on supported Windows 11 configurations,
with independent volume controls. This is real existing competition, not a future rumor;
hardware/driver and rollout requirements still apply. It does not demonstrate mixed
wired/wireless endpoint grouping on this machine. OS licensing applies. Physical
synchronization performance here is untested. [Microsoft announcement](https://techcommunity.microsoft.com/blog/windowsosplatform/share-the-moment-listen-together-with-shared-audio/4522401),
[LE Audio requirements](https://support.microsoft.com/en-us/windows/hardware/bluetooth/check-if-a-windows-11-device-supports-bluetooth-low-energy-audio).

**Voicemeeter.** Virtual mixer/device architecture can receive system audio and feed
multiple physical buses using supported Windows audio backends, with independent bus
levels and synchronization-delay controls. Standard/expanded editions have different
bus counts. Device classes depend on exposed driver interfaces, not brand guarantees.
Delay controls are not proof of universal acoustic synchronization. Installation and
virtual-device routing add setup cost. Proprietary donationware; professional use and
redistribution have specific vendor terms, so it is not an unrestricted open-source
dependency. [Product](https://vb-audio.com/Voicemeeter/),
[manual](https://vb-audio.com/Voicemeeter/Voicemeeter_UserManual.pdf),
[licensing](https://vb-audio.com/Services/licensing.htm).

**Virtual Audio Cable (Eugene Muzychenko).** Creates software cables for app-to-app
audio transport; included Audio Repeater bridges endpoints. Several repeaters can form
a multi-output topology, with per-path configuration, but the cable itself is not a
physical-device synchronization controller. Its shared cable clock does not eliminate
independent hardware drift. Hardware classes depend on the repeater backend and driver.
Kernel driver installation is required for VAC; it is a commercial licensed product
with a trial. Audio Repeater binaries are separately free to use according to the vendor.
No physical compatibility is verified here. [Description](https://vac.muzychenko.net/en/description.htm),
[manual](https://vac.muzychenko.net/en/manual/main.htm),
[purchase/licensing](https://vac.muzychenko.net/en/purchase.htm).

**Audio Router.** GPL-3.0 project with per-application routing and duplication to
multiple devices. Its own changelog reports duplication issues with differing channel
configurations, administrator requirements, and disabled automatic routing because of
application problems. It is not evidence of robust universal routing or synchronized
outputs on current Windows. It exposes application controls rather than a documented
calibrated multi-device clock engine. Relevant as historical prior art, not a dependency
to adopt without maintenance and compatibility investigation. [Upstream](https://github.com/audiorouterdev/audio-router).

**EarTrumpet.** Endpoint/session volume management and moving apps between playback
devices improve the Windows control experience across OS-recognized outputs. It is
not presented as a synchronized multi-output duplication engine. Windows endpoint and
session limitations remain. Its current LICENSE contains MIT text **plus named-entity
exclusions**; do not label it unqualified standard MIT or copy its interface/code.
[Features](https://github.com/File-New-Project/EarTrumpet),
[current license](https://github.com/File-New-Project/EarTrumpet/blob/master/LICENSE).

**AudioHQ.** MIT-licensed C#/NAudio project advertises loopback mirroring to multiple
outputs, per-output gain/mute, adaptive drift compensation and recovery. It is close
prior art, so neither multi-output mirroring nor drift correction should be claimed
as novel. Source-endpoint loopback and backend/device constraints still apply; repository
claims about Bluetooth alignment are not measured evidence for OmniAudio's hardware.
No code was imported or executed. [Repository](https://github.com/UnderFusion/AudioHQ).

## Realistic opportunity and research limits

OmniAudio could improve discovery-to-first-sound setup, explain unsupported combinations,
separate stream status from audibility, provide guided latency calibration, and make
reconnect/group behavior easier to understand. These are product hypotheses. Existing
tools already cover substantial routing/mixing functionality.

Hardware questions remain: whether a laptop codec exposes speakers and analog headphones
independently; whether a Bluetooth adapter/profile permits two concurrent stereo links;
whether microphone activation changes the profile; whether a TV actually renders the
selected endpoint; and how much delay/jitter each path adds. HDMI/DisplayPort presence
depends on the sink and driver. USB/external-card clocks need drift handling. None can
be settled by device names or literature alone.

Primary pages above were consulted; several guessed legacy documentation URLs were
unavailable and are not used as supporting sources. No exhaustive source-code audit,
performance benchmark, paid-product trial, or universal compatibility test was performed.
