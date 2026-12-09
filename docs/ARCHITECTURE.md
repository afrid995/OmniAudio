# Architecture

## Phase 1 endpoint foundation

An owning MTA worker registers IMMNotificationClient before initial enumeration.
Callbacks only signal an AutoResetEvent; the worker reads native state and atomically
publishes immutable snapshots to readers. Five-second reconciliation supplements
coalesced notifications. Failed reads retain last-known data marked stale and retry.
Snapshots include IDs, device properties, state and three default roles; no COM
reference escapes the owner. Unregister, enumerator release and callback reference
release occur on that owner. Shutdown timeout is explicit if a native call hangs.
The --watch console reports changes without modifying Windows policy. Playback keeps
its own existing stream threads and renegotiates format on every invocation.

This manager tracks devices; it does not restart invalidated playback or synchronize
hardware clocks. Enumeration/default reads are eventually consistent, not an atomic
Windows transaction. [Validation](../reports/PHASE_1_ENDPOINT_MANAGEMENT_REPORT.md).
## Phase 0.1 diagnostic additions

The render pipeline remains the same. List mode now queries default roles, documented
endpoint properties, shared-format support, periods and optional connector topology.
A read-only PowerShell script correlates endpoint registry associations with PnP/driver
information. Playback accepts exact endpoint IDs as well as current snapshot indexes.

Playback telemetry now records prefill padding, pre-Start padding, Start-call duration,
start-entry-to-drain time, last-submit-to-drain time, initial padding samples, separate
startup/later empty observations, maximum service gap, read-only session volume/mute,
and IAudioClock values. These measurements do not implement clock synchronization.
Optional API failures are recorded explicitly. No endpoint/session setter is called.
See the [Phase 0.1 report](../reports/PHASE_0_1_HARDWARE_VALIDATION_REPORT.md).

## Implemented Phase 0

```text
Console arguments / interactive selection
  -> MMDevice render endpoint snapshot (all states, stable opaque IDs)
  -> reject duplicates, inactive endpoints and invalid bounds
  -> one owning MTA thread per selected endpoint
       -> activate IAudioClient; read and validate native mix format
       -> precompute identical 440 Hz signal in endpoint format
       -> shared event-driven stream; prefill buffer
       -> readiness countdown + shared start gate
       -> GetCurrentPadding / GetBuffer / copy / ReleaseBuffer
       -> drain / Stop / release COM objects and handles
  -> independent endpoint diagnostics and aggregate exit status
```

Threads do not share COM references. Endpoint IDs cross the thread boundary; each
thread resolves its own device. Signal creation and ordinary logging happen outside
the steady-state refill loop. Each acquired buffer is released, including on managed
copy failure. Failed stream initialization is reported without preventing healthy
workers from proceeding. Ctrl+C signals all workers; normal completion drains submitted
data before Stop. Event waits time out after one second; drain deadline is duration
plus five seconds. Initialization has a 15-second coordinator deadline.

Important limitation: those deadlines cannot interrupt a native driver/COM call that
never returns. Joining threads can consequently wait indefinitely on a broken driver.
Process isolation and a watchdog are possible later remedies, not implemented here.
Abrupt process termination is not equivalent to verified graceful cleanup.

The start gate coordinates requests, not DAC presentation. There is no common hardware
clock or drift controller. QPC records the time just before each Start call; it is not
an acoustic timestamp. Empty-buffer observations are diagnostic hints, not an exact
underrun counter. GetStreamLatency can omit downstream TV/Bluetooth processing; zero
is not proof of zero acoustic latency. Padding drain indicates API-buffer consumption,
not an audible signal at a transducer.

Supported probe formats: 8–192 kHz, one to eight channels, IEEE float32 or signed
PCM16/24/32, including extensible PCM with left-aligned valid bits. Other formats fail
explicitly. Signal length is 1–10 seconds and output count is capped at eight. The same
tone is written to every channel; this is a feasibility signal, not production channel
mapping. No file decoding or resampler is needed for the generated tone.

## Proposed later system (design only)

```text
Selected source: loopback capture / file / process-filtered capture
  -> timestamped canonical PCM frames
  -> bounded fan-out queues (independent readers)
       -> per-output format conversion + adaptive resampling
       -> delay compensation + gain/mute
       -> WASAPI event renderer + device clock telemetry
Control plane: endpoint notifications, lifecycle, group settings, diagnostics
```

Choose a reference timeline, track queue occupancy and IAudioClock positions relative
to QPC, estimate relative clock rate over time, and smoothly adjust each consumer's
resampling ratio. Measure initial acoustic offsets separately. A fixed delay can align
initial latency but cannot correct drift. Delay faster devices toward the slowest
target; do not promise to eliminate a slow wireless transport's inherent latency.

Capture from a physical source endpoint and forward only to other endpoints to avoid
feeding captured audio back into itself. The source remains audible under conventional
endpoint loopback; arbitrary silent virtual input routing may eventually justify a
signed virtual device, but no driver is essential to the current test. Process-filtered
capture is a possible later input, not authority to redirect every application's audio.

Device invalidation should stop only the affected worker, flush its queue, report the
failure, and reconnect by ID under a bounded retry policy. Format changes require
fresh negotiation. Endpoint notifications must enqueue control work rather than do
blocking reconfiguration inside callbacks. Session gain and endpoint master gain have
different scopes; ordinary OmniAudio output gain should not alter other applications.

See [research](TECHNICAL_RESEARCH.md) for API references and unresolved physical constraints.

