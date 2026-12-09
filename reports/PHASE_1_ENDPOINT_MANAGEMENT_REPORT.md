# Phase 1 endpoint management report

Date: 8 December 2026. Scope: native Windows endpoint management and production
stack selection, explicitly authorized after the Phase 0.1 audible baseline.
No GUI, drivers, service, system-audio router, commits or pushes.

## Outcome

PASS for the implemented endpoint-management scope and observed playback regression.
Phase 0.1 previously established Windows, individual and simultaneous audibility on
Realtek + Samsung Miracast and Realtek + Realme Buds N1. Historical failures remain
in the [Phase 0.1 report](PHASE_0_1_HARDWARE_VALIDATION_REPORT.md).
This is not a universal compatibility or acoustic synchronization certification.

## Implementation

- Immutable endpoint snapshots retain opaque IDs, names, description, adapter,
  enumerator, form factor, state, three default roles, timestamps and errors.
- One owning MTA worker enumerates all render states and owns native COM resources.
  Readers receive atomically published snapshots and cannot mutate shared lists.
- IMMNotificationClient callbacks signal a coalescing event; enumeration runs outside
  callbacks. Registration precedes the initial read. Five-second reconciliation
  supplements notifications; failed reads retain explicitly stale data and retry.
- Notification callback lifetime is rooted through unregister and native release.
  Cleanup errors are surfaced. Dispose joins for five seconds; a stuck native call
  cannot be forcibly cancelled and may leave the background owner pending.
- `--watch --seconds 180` displays state/default changes without playing audio or
  modifying settings. It reflects current state, not a complete transient-event audit.
- Existing explicit-ID playback, independent render owners, format validation,
  low-volume bounded signal and timing diagnostics are retained.

Sources: EndpointSnapshot.cs, WindowsEndpointSource.cs, EndpointManager.cs,
WatchCommand.cs, NativeAudio.cs, Program.cs and EndpointManagerTests.cs under src/.

## Production stack and build checks

C# / .NET 10 LTS, Windows x64, direct MMDevice/WASAPI COM interop; no external NuGet
dependencies. SDK 10.0.404 was downloaded from Microsoft after explicit user approval,
verified using the pinned SHA-512 in scripts/install-local-sdk.ps1, and extracted only
to .tools/dotnet. No machine PATH or system-wide installation was performed.
The distributed SDK includes Microsoft .NET Library license terms in
.tools/dotnet/LICENSE.txt and third-party notices. Framework remains a maintained
offline fallback; no native hard-real-time performance claim is made.

- PASS: scripts/build.ps1 and scripts/test.ps1, [build](evidence/phase-1/framework-build.txt),
  [tests](evidence/phase-1/framework-tests.txt).
- PASS: scripts/build-production.ps1, zero warnings/errors,
  [build](evidence/phase-1/production-build.txt).
- PASS: scripts/test.ps1 -Production, [tests](evidence/phase-1/production-tests.txt).
  Each suite reports 972973 assertions, including sample loops, not that many
  independent scenarios. Endpoint management adds 23 assertions covering immutable
  state, roles, recovery, concurrent readers, callback races/storms and owner cleanup.
  Fake devices in tests are synthetic and do not count as hardware evidence.
- Initial sandbox production build failed accessing user NuGet configuration;
  [failure preserved](evidence/phase-1/production-build-initial-failure.txt).
  Automatic approval initially rejected the build because AGENTS.md still described
  the old Phase 0.1 limit. The user's explicit later Phase 1 authorization was recorded,
  the scope instruction updated, and the same build approved and completed.

## Physical reconnect check

Command: production OmniAudio.exe --watch --seconds 180, with DOTNET_ROOT and
DOTNET_ROOT_X64 pointing to the repository-local runtime for that process.
[Full watcher evidence](evidence/phase-1/watch-physical.txt).

PASS: Realme Buds N1 transitioned from ACTIVE to NOT_PRESENT/UNPLUGGED and back to
ACTIVE. All three default roles moved to Realtek during absence and returned to
Realme. The user confirmed reconnecting. These were observed Windows changes;
OmniAudio did not set defaults or change pairing. 1155 callbacks, 576 refreshes,
25 endpoint records at completion, cleanup completed, exit 0. Multiple transitions
were observed; historical Bluetooth records are not additional connected hardware.

## Production playback regression

All commands below used `.tools/dotnet/dotnet.exe build/production/OmniAudio.dll`.
Realtek ID: `{0.0.0.00000000}.{a022b902-7ab5-430d-acfe-1617ddd97e68}`.
Realme ID: `{0.0.0.00000000}.{22067d86-dba1-45e8-a72f-e66faeba59e3}`.
Each selected stream negotiated 48000 Hz stereo float32 with a 100 ms buffer.
Realme had previously negotiated 44100 Hz in Phase 0.1; formats are read afresh.
Signal: 440 Hz, -34 dBFS peak, 20 ms fades. Session scalar 1, unmuted, read-only.

1. `--play REALTEK_ID,REALME_ID --seconds 3`: API PASS, two streams drained and
   released, exit 0. Physical dual-output FAIL: user explicitly answered "Only earbuds".
   [Evidence](evidence/phase-1/production-playback.txt).
2. `--play REALTEK_ID --seconds 3 --allow-single`: API PASS, 144000 frames, Stop S_OK,
   released. Physical PASS: "Yes, laptop heard".
   [Evidence](evidence/phase-1/production-realtek-isolation.txt).
3. `--play REALTEK_ID,REALME_ID --seconds 5`: API PASS, 240000 frames per stream,
   Stop S_OK and released. Physical simultaneous PASS: "Yes, both" to the explicit
   same-interval question. [Evidence](evidence/phase-1/production-pair-retest.txt).

The repeat followed a request to listen with one earbud removed. No code or system
setting changed between these tests. The first silence's cause is UNKNOWN; it is
not attributed to listening conditions, the runtime or a repaired engine defect.
The later pass does not erase that failed observation. No confirmed playback defect
was identified from these tests requiring a code correction.

On the final pair run Realtek Start took 451.618 ms and start-entry-to-drain 5343.669 ms;
Realme took 311.806 ms and 5312.425 ms respectively. Realtek's first padding was zero,
with one startup-empty observation; both had zero later-empty-while-feeding observations.
These do not prove absence of audible gaps. Reported API latency zero is not acoustic
latency. Acoustic skew, drift and continuity remain unmeasured/uncharacterized.

## Limitations and readiness

NOT TESTED: mid-playback unplug recovery, prolonged stress, hostile native-call hangs,
exclusive contention, USB/wired/verified HDMI/two-Bluetooth combinations. Endpoint
management does not automatically restart an invalidated playback stream. Windows
enumeration/default reads are eventually consistent, not a transactional OS snapshot.

Phase 0.1 feasible pairs remain supported by explicit historical observations;
Phase 1 endpoint foundation and current production pair retest pass. Intermittent
silence remains an unresolved reliability limitation before a production router.
Further phases need separate scope authorization.

Git status: repository files remain untracked on main; no commits, pushes or published
artifacts were created. SDK/build outputs are ignored. Previous evidence is retained.
