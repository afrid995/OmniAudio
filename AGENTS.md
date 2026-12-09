# OmniAudio development instructions

These instructions apply throughout this repository.

- The 9 December 2026 end-to-end request authorizes remaining application phases:
  live user-mode capture/routing, processing, synchronization estimates, recovery,
  native desktop UI, profiles, tests and local packaging. Preserve existing playback.
  Drivers, system-wide installations, destructive operations and publishing still
  require separate approval. No unrelated cloud, database or AI features.
- Inspect existing code and evidence before changing architectural decisions.
- Use native Windows audio APIs; do not assume endpoint presence means that
  hardware can play concurrently. Never fabricate devices or test outcomes.
- Keep automated API evidence, physical audibility, and measured synchronization
  separate. Unavailable or unconfirmed hardware combinations are NOT TESTED.
- Require Windows baseline and individually confirmed OmniAudio playback on two
  physical endpoints before the Phase 0.1 simultaneous test. Preserve old evidence;
  record PASS, FAIL, NOT TESTED, and BLOCKED without treating silence as an API failure.
- Never install software/drivers or change system configuration without approval.
- Never commit, push, or publish without explicit authorization.
- Production target is C#/.NET 10 LTS on Windows x64; keep shared probe sources
  compatible with the Framework fallback while it is maintained. Use four spaces,
  descriptive names, checked HRESULTs, bounded allocations, and explicit ownership.
- Keep COM interfaces in NativeAudio.cs with exact SDK method ordering and layout.
- Create and release each playback stream on its owning MTA thread. Avoid logging,
  allocation, locks, and unbounded work in the steady-state rendering loop.
- Preserve endpoint IDs and independent error diagnostics. Do not change default
  devices, master volumes, pairing, or exclusive-mode settings during tests.
- Run scripts/build.ps1 and scripts/test.ps1 after code changes. Add meaningful
  regression cases for format handling, buffer bounds, selection, and cleanup.
- Also run scripts/build-production.ps1 and scripts/test.ps1 -Production for
  production changes. The user approved SDK 10.0.404 only inside .tools/dotnet;
  this does not authorize system-wide installation or machine PATH changes.
- Hardware tests require explicit endpoint selection and a low-volume bounded
  signal. Record command, date, format, errors, and human observations separately.
- Report limitations and failed checks, including sandbox limitations. A passing
  build or stream submission never proves audible playback or universal support.
- Keep dependencies minimal; document source, version and license before adding.
- Maintain PROJECT_STATUS.md with completed work, validation, open issues and exact
  next actions. Never label the application production-ready with unresolved gates.
- Never route endpoint loopback back to its source. Source audio already remains
  audible there; software gain/delay controls apply only to forwarded streams.
- Finalized scope (9 December 2026): driverless user-mode system-wide forwarding
  (plus optional single-process-tree capture) with accepted direct-source
  limitation. Concurrent many-to-many per-application routing and virtual audio
  drivers are discontinued.
