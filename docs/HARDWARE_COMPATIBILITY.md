# Hardware compatibility and physical validation

## Latest verified status — Phase 1

Realtek + Samsung Miracast and Realtek + Realme Buds N1 passed user-confirmed Windows,
individual and simultaneous tests in Phase 0.1. Samsung is disconnected now. Realme
reconnection and default-role changes were observed in Phase 1. The .NET 10 pair test
was initially heard only in earbuds; a Realtek-only isolation and five-second pair
retest then passed. Cause of the earlier silence remains unknown; it is not erased.
Wired/USB/verified HDMI/two-Bluetooth combinations remain NOT TESTED.
[Latest evidence](../reports/PHASE_1_ENDPOINT_MANAGEMENT_REPORT.md).

## Historical observations below

The following sections preserve the earlier Phase 0/initial Phase 0.1 inventory and
failed results. Their pending tests and next steps describe that historical moment;
current outcomes above and the linked reports supersede them.
## Phase 0.1 update — 8 December 2026

Read-only device correlation now maps Digital Output to `[TV] Samsung 4 Series (32)`
over **Wi-Fi Direct / Miracast**. Its registry device path matches the present Miracast
PnP instance exactly. The Windows baseline and fresh individual listening results are
pending; no new audible-pair success is claimed. See the
[Phase 0.1 investigation](../reports/PHASE_0_1_HARDWARE_VALIDATION_REPORT.md).
The Phase 0 snapshot and unsuccessful observations below are preserved as history.

Date: 8 December 2026, Asia/Calcutta. This is a host-specific snapshot, not a product
support list. Full names, IDs and states: [enumeration evidence](../reports/evidence/endpoints.txt).

## Observed endpoint inventory

25 rendering endpoint records: **2 ACTIVE, 1 UNPLUGGED, 22 NOT_PRESENT, 0 DISABLED**.
Historical Bluetooth names are not currently connected devices.

- `Speaker (Realtek(R) Audio)` — ACTIVE, index 14 in the saved snapshot.
  ID `{0.0.0.00000000}.{a022b902-7ab5-430d-acfe-1617ddd97e68}`.
  User confirmed tone from the laptop speaker. Subsequent Windows master scalar
  0.560, muted False. No level or mute settings were modified.
- `Digital Output ()` — ACTIVE, index 22 in the saved snapshot.
  ID `{0.0.0.00000000}.{dcfb2117-caf6-455c-bebd-343621714328}`.
  User identifies it as a Samsung TV. **User did not hear the tone from the TV.**
  Subsequent Windows master scalar 0.940, muted False. The physical transport and
  endpoint-to-TV mapping have not been independently verified. Do not assume that
  this is an HDMI endpoint merely from its name or the presence of a television.
- `Headphone (Realtek(R) Audio)` — UNPLUGGED. No wired test was run.
- Bluetooth headphones/speakers/headsets and NVIDIA display audio entries shown in
  the inventory — NOT_PRESENT. No connected USB audio endpoint was identified.

## Test results

**Laptop speaker + user-identified Samsung TV endpoint:** concurrent API test attempted
twice, including an unsandboxed host run. Both streams accepted shared float32 stereo
at 48 kHz, submitted 144,000 frames each, drained, and Stop returned S_OK. This establishes
two functioning API stream paths, not two functioning acoustic outputs. Physical outcome:
speaker audible, TV not audible. **Dual audibility NOT ACHIEVED in this test.**
Synchronization NOT MEASURED. See [host log](../reports/evidence/playback-host-pair.txt).

Required combinations:

- Laptop speakers + Bluetooth headphones: **NOT TESTED**; no active Bluetooth output.
- Wired headphones + Bluetooth headphones: **NOT TESTED**; wired unplugged and Bluetooth absent.
- Two Bluetooth headphones: **NOT TESTED**; no two active Bluetooth outputs.
- USB audio + internal speakers: **NOT TESTED**; no identified active USB audio device.
- HDMI audio + another output: **NOT TESTED as a verified HDMI combination**. The
  user-identified TV endpoint was exercised with Realtek, but HDMI transport is unverified
  and TV audibility failed. Do not convert this into HDMI compatibility evidence.

## Repeatable physical procedure

1. Record date, Windows build, device models, connection types, driver versions, any
   Bluetooth profile, and the observer. Connect only hardware actually available.
   Do not pair/install/change settings automatically.
2. Run `--list`; save output. Confirm each selected endpoint maps to the intended
   physical device. If fewer than two relevant endpoints are ACTIVE, record NOT TESTED
   with the reason. Historic names are not substitute devices.
3. Keep physical volume low. Check each path independently using current indexes and
   `--play INDEX --seconds 3 --allow-single`. Record API result and heard/not heard.
   If an endpoint is silent, stop claiming pair feasibility and isolate that path.
4. Run `--interactive` and select both active outputs. Have an observer listen directly
   to each device. Record heard/not heard/uncertain, distortion, gaps and apparent echo.
   Save complete stdout/stderr and exit code; record the actual endpoint IDs.
5. Repeat if both are audible. A sustained tone cannot measure synchronization precisely;
   later authorized work should use timestamped impulses and a common recording path
   with cross-correlation, then a long-duration drift test. Do not infer sync from Start
   timings or subjective absence of echo.
6. On available removable hardware, test Ctrl+C and disconnect during a ten-second
   run. Healthy streams should continue after another fails, and the process should
   release its resources. Re-enumerate after reconnect. These cases have not yet been
   physically exercised; a hung native call can outlast the probe's deadlines.
7. Preserve previous observations and append new dated results; do not replace a failed
   physical observation with a passing API result.

For each of the five combinations, apply the same procedure. For wired+speaker tests,
also check whether plugging the jack removes/mutes the speaker endpoint. For two
Bluetooth outputs, record stereo versus hands-free profiles and adapter limitations.
For HDMI, confirm the TV/monitor input and speaker/audio destination. For USB, verify
the independently clocked device remains active after other outputs start.

## TV diagnostic next step

Windows endpoint mute/zero master volume did not explain the TV silence at inspection.
Receiver volume, selected TV input/output, Windows per-app/session mute, endpoint mapping,
driver routing, signal level and transport remain possible causes, not established facts.
With the user present, verify a normal Windows test sound on the mapped TV endpoint,
then the single-endpoint probe. Any system-setting changes require explicit approval.
No HDMI/TV settings, default route, or master/session volumes were changed in Phase 0.

