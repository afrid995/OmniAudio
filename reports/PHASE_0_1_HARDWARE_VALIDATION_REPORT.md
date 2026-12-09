# Phase 0.1 — Physical feasibility and root-cause investigation

Date: 8 December 2026 (Asia/Calcutta). Status: **PASS for the observed physical
feasibility acceptance tests**. The user confirmed Windows, individual OmniAudio,
and simultaneous audible playback on Realtek + Samsung Miracast and, subsequently,
Realtek + Realme Buds N1. Phase 1 endpoint management is now explicitly authorized.
The dated/checkpoint sections below retain the investigation history, including
earlier blocked states and the original unsuccessful Samsung test. Final findings
at the end supersede earlier pending statuses; acoustic synchronization is unmeasured.

## Evidence and physical mapping

Previous Phase 0 evidence is preserved unchanged in `reports/evidence/`. New logs
are in [evidence/phase-0.1](evidence/phase-0.1/).

Read-only metadata establishes the endpoint-to-device chain:

- Realtek endpoint `{0.0.0.00000000}.{a022b902-7ab5-430d-acfe-1617ddd97e68}`:
  description Speaker, interface Realtek(R) Audio, INTELAUDIO enumerator, Speakers
  form factor (1). Connected topology path contains VEN_10EC/DEV_0245 and
  rearlineouttoposst. PnP identifies Realtek(R) Audio; driver 6.0.9712.1, oem97.inf.
- Digital endpoint `{0.0.0.00000000}.{dcfb2117-caf6-455c-bebd-343621714328}`:
  description Digital Output, AudioEndpointPlugin enumerator, blank interface name,
  UnknownDigitalPassthrough form factor (9). Registry association is
  `{1}.SWD\WIFIDIRECT\D2:C2:4E:96:B9:86#MIRACAST`. PnP resolves that exact device to
  **[TV] Samsung 4 Series (32)**, Miracast class. Microsoft miradisp.inf driver
  10.0.26100.9818. This is evidence of a Samsung wireless-display audio mapping;
  it is not inferred from the generic endpoint name or called HDMI.
- Digital Output is default for Console, Multimedia and Communications in the initial
  Phase 0.1 snapshot. No defaults were changed by this investigation.
- Endpoint master scalars: Realtek 0.560, Digital 0.940; both unmuted. These do not
  establish receiver volume or session audibility.
- Both report 48,000 Hz, stereo, float32, block alignment 8; exact mix format accepted
  by shared-mode IsFormatSupported (S_OK). Default period 100,000 x100ns (10 ms),
  minimum 30,000 x100ns (3 ms).
- Realtek exposes one connected Software_IO connector (type 2, flow 0). Samsung
  plugin IDeviceTopology activation returns E_NOINTERFACE; its connector topology
  is unavailable, not evidence of a disconnected TV. Device instance-ID property
  is VT_EMPTY on both endpoints, so PnP/registry correlation supplies the mapping.
- Initial live inventory remains 25 render records: two ACTIVE, one UNPLUGGED,
  22 NOT_PRESENT. No additional device has yet been confirmed connected.

Sources: [endpoint inspection](evidence/phase-0.1/endpoints-initial.txt),
[Windows/PnP/driver mapping](evidence/phase-0.1/windows-device-mapping.json).
Registry values supplement documented MMDevice properties; raw property keys are
preserved so undocumented fields are not misrepresented as a public API contract.

## Focused implementation review

- **MMDevice enumeration:** uses eRender and all-state mask, prints IDs/states,
  releases device/store/collection/enumerator. No silent fallback to default output.
  Active status proves API availability, not physical audibility.
- **COM declarations:** reviewed against Windows SDK 10.0.26100.0. Eleven interface
  IIDs and complete vtable method order pass an automated SDK comparison. Reviewed
  HRESULT preservation, uint/64-bit widths, BOOL marshalling, Unicode strings and
  24-byte x64 PROPVARIANT. No newly confirmed ABI defect explains the silence.
  The old collection IID error was already corrected in Phase 0.
- **Selection:** original indexes are safe within one snapshot, but unsafe to reuse
  after enumeration changes. Added exact-ID selection and duplicate alias rejection.
  Playback still resolves and rechecks active state on each owning MTA thread.
- **Initialization/format:** shared event-callback mode, 100 ms requested buffer,
  periodicity zero, native mix format. Float32 stereo encoding matches the two
  reported formats; no unsupported format is silently substituted. Channels receive
  identical tone samples. No evidence presently implicates sample packing.
- **Prefill/start:** prefill occurs before Start as documented. Readiness gate coordinates
  API requests only. Prefill can wait while another endpoint initializes; new telemetry
  records padding after prefill and immediately before Start to test whether it persists.
- **Buffer submission/padding:** available space is capacity minus padding, capped by
  remaining frames. Padding above capacity is rejected. Acquired buffers are released
  even after a managed copy failure. Frames are counted only after successful release.
- **Drain/termination:** submitted data is considered drained when padding reaches zero.
  That measures engine-buffer consumption, not sound at the TV. Stop follows drain;
  downstream transport latency is not physically measured. A premature downstream
  cutoff is a hypothesis requiring Windows/single-device comparison, not a proven bug.
- **HRESULTs:** mandatory stream calls checked independently. Optional diagnostic
  failures print HRESULTs without being interpreted as success. Session volume/mute
  is now queried after stream initialization; endpoint volume alone was insufficient.
- **Cleanup:** render/client/device references, format memory and event handles have
  explicit ownership/finally cleanup. New clock/session/topology resources follow it.
  A native call that never returns can still block Join; no driver-hang guarantee exists.
- **Real-time behavior:** signal generation allocates before streaming. Steady-state
  servicing avoids console logging and uses fixed storage for initial padding samples.
  Windows scheduling/GC can still cause starvation; short tests are not stress proof.

[SDK review output](evidence/phase-0.1/sdk-interop-review.txt).

## Timing findings and corrections

Phase 0 reported Realtek 2,891 ms, Digital 2,998 ms, and 100 ms endpoint buffers.
Its stopwatch began **after** Start returned. Thus its reported duration omits Start
call time and is not total start-entry-to-drain time. The discrepancy is approximately
one buffer, but the old logs cannot show whether Start consumed that time or whether
prefill/padding behavior differed. No retrospective root cause is asserted.

The old empty-buffer counter also combined the first post-Start observation with
subsequent empty observations while feeding. It cannot identify a steady-state underrun.
New telemetry separates startup-empty, later-empty-while-feeding and normal final drain;
records first 16 padding values and maximum service gap; and captures prefill, Start
entry/return, last submission, drain, QPC frequency and IAudioClock position/frequency.
Clock HRESULT S_FALSE remains explicitly approximate. API latency is printed in raw
100ns units as well as milliseconds. Zero is not equated with zero acoustic latency.

Confirmed corrections are diagnostic accounting and repeatable endpoint selection.
No render-engine change is claimed to fix the TV silence without physical evidence.

Primary references: [Start and prefill](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclient-start),
[padding semantics](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclient-getcurrentpadding),
[API latency](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclient-getstreamlatency),
[device topology](https://learn.microsoft.com/en-us/windows/win32/api/devicetopology/nn-devicetopology-idevicetopology).

## Windows playback baseline — pending

User was asked to run `mmsys.cpl`, Playback, each endpoint's Properties, Advanced,
Test, without changing defaults, formats or levels, and report the physical destination
heard or Windows error. Realtek: **NOT TESTED / confirmation pending**. Digital Output:
**NOT TESTED / confirmation pending**. Phase 0 OmniAudio audibility is not a substitute
for a normal Windows baseline.

## Individual OmniAudio and simultaneous playback — pending

Fresh Phase 0.1 individual runs: **NOT TESTED**, awaiting baseline/listener coordination.
Phase 0 user confirmation remains laptop audible, TV inaudible; not overwritten.
Additional available hardware was requested; none is yet confirmed by the user.
Simultaneous Phase 0.1 test: **BLOCKED**, since two individually verified physical
OmniAudio outputs have not been established. Do not replay a pair and call API success
physical validation. No synchronization claim is made.

## Automated validation

- Build: **PASS**, x64 optimized, warning level 4, warnings-as-errors.
- Existing plus new regressions: **PASS**, 972,950 assertions (mostly per-sample checks,
  not independent scenarios). New cases distinguish startup/later/final-drain emptiness,
  verify QPC unit conversion, select by ID after reorder and reject missing IDs/aliases.
- Actual MMDevice enumeration, format and available topology diagnostics: **PASS**;
  unsupported metadata is explicitly recorded, not fabricated.
- Full SDK IID/vtable order checks: **PASS** for all eleven interfaces.
- Physical individual/dual playback: statuses above; **NOT TESTED / BLOCKED**, not PASS.

[Build](evidence/phase-0.1/build.txt), [tests](evidence/phase-0.1/automated-tests.txt).

## Root cause and Phase 1 readiness

**Established:** Digital Output maps to the Samsung Miracast device, not HDMI; endpoint
master mute/zero level do not explain the initial silence; old timing conflates distinct
intervals and startup observations. **Not established:** why the Samsung path was silent,
whether normal Windows playback works, whether session/transport/receiver behavior or
OmniAudio is responsible, and whether any pair can play audibly together.

Phase 0.1 acceptance is **NOT MET**. Phase 1 remains **BLOCKED / NOT READY**. Required
next evidence is Windows baseline, individual OmniAudio listening confirmations on two
devices, then explicit same-interval dual-device confirmation. No hardware purchase is
required; unavailable hardware must be recorded honestly.

Git remains `main`, no commits or remote; files are untracked from initialization.
No commit, push, publication, driver installation or system-setting change was performed.
This in-progress report is not a declaration that the investigation is complete.

## Resumed physical validation — current checkpoint

Endpoint refresh: PASS. The only ACTIVE render endpoints remain Realtek Speaker
and Digital Output (previously mapped to Samsung Miracast). Both are unmuted and
report 48 kHz stereo float32. Wired headphones are UNPLUGGED; Bluetooth records
are NOT_PRESENT. No new physical output was discovered.

Windows baseline: awaiting user listening results on these two devices.
Fresh individual OmniAudio and dual-output tests: NOT TESTED pending that baseline.
Phase 1 readiness: BLOCKED; no new audibility claim. No code changes, so build and
regression checks were not unnecessarily repeated. No commit or settings change.
Snapshot: [endpoint refresh](evidence/phase-0.1/endpoints-resume-20261208-121744.txt).

## Windows baseline confirmed; Realtek individual test initiated

User explicitly reported: "Realtek: heard TV:heard" for normal Windows playback.
Windows baseline: PASS on both physical devices. This confirmation is distinct from
OmniAudio playback and does not establish simultaneous output.
Realtek-only OmniAudio run: API exit 0; audible confirmation pending. [Run log](evidence/phase-0.1/realtek-individual-20261208-121939.txt).

## Individual listening checkpoint

User answered "yes heard" after the Realtek-only OmniAudio test: audibility PASS.
Continuity was not explicitly characterized; do not infer a glitch-free result.
Realtek telemetry: Start call 172.377 ms; start-entry-to-drain 3065.422 ms;
post-Start interval 2893 ms. Prefill padding was 4800 frames both after prefill and
before Start; first post-Start padding was zero. Startup-empty=1, later-empty-while-
feeding=0. This run demonstrates why the old post-Start duration omitted significant
Start-call time; it does not prove the exact cause of historical runs or acoustic timing.
TV-only OmniAudio run: API exit 0; audible confirmation pending. [Run log](evidence/phase-0.1/tv-individual-20261208-122019.txt).

## TV individual confirmation and simultaneous test

User answered "yes heard" to the explicit Samsung TV-speakers question after the
TV-only OmniAudio run. Individual OmniAudio audibility: PASS on both Realtek and
Samsung Miracast. Windows baseline was also confirmed on both. TV individual run
submitted 144000 frames, Stop S_OK, session scalar 1/unmuted, startup-empty=0,
later-empty-while-feeding=0. No acoustic synchronization or continuity claim inferred.

A five-second simultaneous test was then attempted on these same two endpoint IDs.
Simultaneous API exit: 0. Same-interval audibility confirmation pending. [Run log](evidence/phase-0.1/simultaneous-20261208-122045.txt). Phase 1 remains pending this physical result; no code or settings changed.

## Samsung pair confirmation preserved

Following the five-second simultaneous Realtek + Samsung Miracast test, the user
answered "yes" to the question asking whether both devices were heard during the
same interval. Simultaneous audibility: PASS for that pair. Because the question
also asked about interruptions, the brief answer does not independently establish
absence of gaps; continuity remains uncharacterized. Acoustic synchronization was
not measured. Previous unsuccessful Phase 0 evidence remains unchanged.

The user subsequently disconnected Samsung Miracast and requested validation of
Realtek + Realme Buds N1. Phase 0.1 finalization and Phase 1 endpoint-management work
are now explicitly authorized conditional on successful confirmation of this new
pair. No GUI, drivers, commits or pushes are authorized.

Realme Windows baseline: PASS, user explicitly answered yes to hearing normal Windows audio through Realme Buds N1. Realme-only OmniAudio API exit: 0; listening confirmation pending. [Run log](evidence/phase-0.1/realme-individual-20261208-174628.txt).

Realme-only OmniAudio audibility: PASS, user answered yes to hearing the tone through Realme Buds N1. Realtek-only verification with TV disconnected: API exit 0; fresh listening confirmation pending. [Run log](evidence/phase-0.1/realtek-realme-context-20261208-174647.txt).

Realtek-only playback with TV disconnected: audible PASS, user answered yes. Both current devices now have individually confirmed Windows and OmniAudio playback. Five-second Realtek + Realme simultaneous run: API exit 0; same-interval listening confirmation pending. [Run log](evidence/phase-0.1/realtek-realme-simultaneous-20261208-174708.txt). Conditional Phase 1 authorization has not yet been activated by this pair's confirmation.

## Final Phase 0.1 acceptance and Phase 1 authorization

User confirmed "yes" to hearing both the laptop speaker and Realme earbuds during
the same five-second interval, after individually confirming each and confirming
Windows playback. Thus the Realtek + Realme pair passes the audible feasibility gate.
Realtek submitted 240000 frames at 48 kHz; Realme submitted 220500 at 44.1 kHz.
Both Stop calls returned S_OK and stream resources were released. Both recorded
zero later-empty-while-feeding observations; Realtek had one startup-empty observation.
These API observations do not establish glitch-free output or acoustic synchronization.

Acceptance: two identified working endpoints PASS; individual audible OmniAudio PASS;
same-interval dual audibility PASS; build/regressions PASS from the validated Phase 0.1
build; evidence-backed reporting PASS. Continuity remains not explicitly characterized.
Other USB/wired/HDMI/two-Bluetooth combinations remain NOT TESTED.

The earlier Samsung silence was not reproduced in the later confirmed Windows,
individual and simultaneous tests. Its historical cause remains UNKNOWN; no claimed
engine fix or receiver-setting change is attributed to that improvement. Identification
as Miracast and corrected timing accounting are established findings. Preserve the
original failed result and all logs.

The user's latest instruction authorizes Phase 1 after this confirmation: reliable
endpoint enumeration/identification, states/default roles, connection notifications,
thread-safe endpoint management, error handling/COM cleanup, and production stack
selection. This condition is now satisfied. No GUI, drivers, commits or pushes.
The user separately approved repository-local .NET SDK 10.0.404 installation.

## Phase 1 follow-up: reconnect and production playback

See the [Phase 1 report](PHASE_1_ENDPOINT_MANAGEMENT_REPORT.md) for implementation,
checks and actual reconnect/default-role notifications. On 8 December 2026 the first
.NET 10 three-second pair test was heard only in Realme earbuds: physical dual FAIL
with API PASS. A Realtek-only isolation was then confirmed audible, and a five-second
pair retest was explicitly confirmed "Yes, both" during the same interval: PASS.
No code or audio setting changed between these tests. Cause of the earlier silence
remains UNKNOWN. Preserve all three logs and earlier acceptance evidence. This limits
repeatability claims; it does not undo the observed earlier physical feasibility pass.
