# Technology evaluation and decision

Evaluated 8 December 2026 after environment inspection and primary-source research.
No comparative performance benchmark was performed. Performance statements below
are engineering tradeoffs, not measured latency rankings.

## C# and .NET

Full Windows audio capability is reachable through COM interop; NAudio supplies
higher-level wrappers. Managed memory and exceptions simplify the control plane,
diagnostics and testing. GC/JIT pauses can affect audio deadlines; preallocation and
event-driven servicing reduce application work but do not make .NET hard real-time.
Underlying driver, buffer and transport behavior usually dominates a short shared-mode
probe; language alone does not determine latency. COM layouts and reference ownership
remain native integration risks. Managed debugging is convenient, with native debugging
needed for interop failures. Modern .NET is portable, but WASAPI and Framework are not.
Framework deployment depends on the installed Windows runtime; modern .NET requires
an SDK to build and a runtime or larger self-contained deployment. NAudio is MIT-licensed
but adds versioning and dependency review. [NAudio repository](https://github.com/naudio/NAudio).

## C++ with native Windows APIs

Direct SDK interfaces expose endpoint enumeration, event streams, device clocks and
MMCSS without managed transitions. RAII and preallocated buffers can give predictable
ownership and allocation behavior; memory safety, races and COM lifecycle errors are
manual responsibilities. Native debuggers and ETW are strong diagnostic tools. This
is a good candidate for a measured low-latency engine, not an automatic guarantee of
lower acoustic latency. WASAPI remains Windows-specific; portable DSP can be isolated
later. Deployment must choose static/dynamic runtime and x64/ARM64 builds. The local
MinGW.org GCC 6.3.0 targets 32-bit mingw32 and lacks audioclient.h; Visual Studio's
installation inventory is empty. Windows SDK headers alone are not a C++ toolchain.
A current native toolchain would need approval to install. [WASAPI](https://learn.microsoft.com/windows/win32/coreaudio/wasapi).

## Rust

Rust offers deterministic destruction without a GC and memory safety for ordinary
code. Windows bindings expose native COM APIs, but unsafe boundaries, thread affinity
and real-time discipline still need review. CPAL offers portable audio I/O, but that
does not automatically provide Windows session policy, a virtual routing device, or
multi-device synchronization. Native debugger support exists; mixed COM/async ownership
can make investigation more involved. Builds introduce Cargo dependencies and a native
linker/SDK requirement on the usual MSVC target. No rustc/cargo was found locally.
The windows-rs and CPAL projects use permissive MIT/Apache-2.0 licensing; verify all
selected transitive licenses before adoption. [Windows bindings](https://github.com/microsoft/windows-rs),
[CPAL](https://github.com/RustAudio/cpal).

## Hybrid managed control plane and native engine

C# can manage configuration, lifecycle and eventual UI while a C++ or Rust engine
handles bounded queues, resampling and clock tracking. This can isolate GC from the
rendering path and preserve familiar Windows controls. It adds a C ABI, ownership
contracts, two build/debug toolchains, deployment architecture matching, and error
translation. Portability benefits require deliberately portable engine boundaries.
No evidence yet justifies that integration cost for a three-second tone experiment.

## Decision

**Phase 0: C# 5 / installed .NET Framework 4.x, x64 console, direct MMDevice and
WASAPI COM interop, no external packages.** This combination meets the actual test
requirements, permits explicit HRESULT and buffer inspection, has modest bounded
processing needs, and builds offline without changing the host. Availability supports
the decision; it is not a claim that legacy Framework is the best production stack.
The executable is a managed Windows desktop program calling native APIs, not a native
machine-code-only C++ application.

The deliberate cost is hand-maintained COM declarations. A collection IID error found
during the first enumeration was corrected against Windows SDK 10.0.26100.0, demonstrating
why actual API smoke tests matter. No NAudio source was copied or package installed.

For the next authorized phase, retain the Windows shared-mode architecture and evaluate
a supported modern .NET toolchain/maintained NAudio release against the direct probe.
Move the rendering engine to C++ (or adopt a hybrid) only if measured underruns, clock
control, tracing or latency requirements justify it. Do not lock the production stack
based solely on this short feasibility run. Hard real-time guarantees are outside
Windows user-mode application control in every candidate.

## Phase 1 production decision — 8 December 2026

Selected C#/.NET 10 LTS on Windows x64 with direct MMDevice/WASAPI COM interop.
SDK 10.0.404 is pinned in global.json, downloaded from Microsoft with explicit approval,
SHA-512 verified and stored only in .tools/dotnet. No external NuGet dependency is added.
The distribution includes Microsoft .NET Library license terms and third-party notices.
.NET 10 LTS support runs to 14 November 2028 according to the
[Microsoft support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core).

The control-plane implementation and existing render probe pass on both modern .NET
and the offline Framework fallback. Direct bindings retain diagnostic control and avoid
an unnecessary wrapper migration. C++/hybrid remains a future option if measured needs
justify it. This selection is not a low-latency benchmark or hard-real-time guarantee.
Production audible playback and reconnect evidence, including an unresolved transient
silence, are in the [Phase 1 report](../reports/PHASE_1_ENDPOINT_MANAGEMENT_REPORT.md).
