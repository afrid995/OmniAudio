# OmniAudio 0.5.1 — Windows user guide

This unsigned validation build processes audio locally. No account, network service,
driver, microphone recording or default-device changes are needed (the optional
GitHub Releases update checker in **Settings** is manual by default). Read
KNOWN_LIMITATIONS.md before relying on it for uninterrupted playback.

## Install and launch

Use `OmniAudio-Setup-0.5.1.exe` to install for your Windows account, or extract the
portable ZIP (`OmniAudio-0.5.1-win-x64.zip`) and open `OmniAudio.Desktop.exe`. The package
includes the .NET runtime; no SDK is needed. Setup uses `LocalAppData\Programs\OmniAudio`,
adds a Start menu entry and a per-user uninstall entry. It refuses to overwrite an existing
installation. Close OmniAudio and uninstall the old version before installing another build.
Always verify downloads against `SHA256SUMS.txt` and do not bypass Windows security warnings
for untrusted sources.

## Route normal audio

1. Keep physical listening volume low. Play normal audio on one Windows output.
2. Select that output under Capture from, or follow the Windows multimedia default.
3. Check Route beside other connected output devices. The capture source is excluded.
4. Click Start routing. The source continues playing directly; OmniAudio forwards
   copies to the checked outputs. Stop ends forwarding and releases its streams.

Volume, mute, 3-band EQ (`Bass`, `Mid`, `Treble` `±12 dB`) and extra delay apply only to forwarded copies. Master scales all
forwarded streams; neither it nor Pause silences the original source. Gains start
at 50% master and 50% per output (25% combined). Volume never changes Windows master
or other applications. Delay accepts 0–2000 ms and adds to buffering/transport latency.
Out-of-range cell edits in the grid are clamped to valid bounds without stopping live
routing. Use **Calibrate delay** (or CLI `--calibrate`) while idle to measure relative
arrival time via the default microphone.

Compensate clock drift uses a bounded resampling controller to stabilize queues.
It does not measure speaker/earbud acoustic timing or promise exact synchronization.
Clipping is bounded at the output; high-level input may still sound distorted.

## Capture one application

Open the Application list and select a running windowed application. On supported
Windows builds, documented process-loopback captures its process tree. Select the
application's original output under Capture from to exclude that directly audible
path. The filter follows process identity for this session; it is not saved in profiles.
Select another process explicitly after it exits. Browsers may use shared subprocesses;
this is process-tree filtering, not a per-tab selector.

This does not move or mute the original application, bypass protected content, or
guarantee exclusion of audio the application itself sends directly to other outputs.
If it uses several direct outputs, do not forward to those outputs. Use Windows/app
controls yourself to choose its original destination. No undocumented routing policy
setter is used.

## Devices, profiles and tray

Selected outputs retry after invalidation and reconnect by endpoint ID. Healthy
renderers continue if another output fails. Following a default change stops old
renderers before opening the new source, avoiding recursive capture; a gap is expected.
Disconnected selected devices remain visible for recovery. Unknown devices are not
automatically selected. Save/load/delete named profiles locally; loading a profile
while running applies its output choices. Profiles do not auto-start audio.

To tray keeps routing active. Double-click the tray icon to restore the window.
Exit stops the audio worker. A hung native driver can cause forced worker termination;
the UI reports that graceful cleanup was unconfirmed. Restart the app before retrying.

## Diagnostics and troubleshooting

Export diagnostics saves counters and endpoint identifiers only when requested.
No audio files are recorded. Queue starvation can occur when the source becomes silent;
it is not by itself evidence of an audible dropout. Device/QPC ppm is an API estimate,
not acoustic drift. Check the independent output error if one device is silent.

For silence: confirm normal Windows playback on that device, then individual OmniAudio
playback, then the pair. Confirm source selection, content eligibility and physical
volume without assuming successful API counters prove sound. Earlier intermittent
silence remains unexplained. Optional exclusivity or driver settings require the user
to decide; OmniAudio does not change them.

## Uninstall and local data

Close the app, then use Windows Installed apps or Uninstall.exe. Uninstall removes
the installation and shortcut, keeping profiles in LocalAppData/OmniAudio/profiles.json.
Delete that small profile folder yourself if you also want preferences removed.
The uninstall helper may remain in the Windows temporary folder; normal temporary-file
cleanup can remove it. No service, driver or auto-start task is installed.
