# Dependencies and licensing

Application: C#/.NET 10 LTS, Windows x64, direct MMDevice/WASAPI. UI: Windows Forms,
chosen for maintained native Windows integration, keyboard-accessible standard controls,
tray support, and existing SDK support. No NAudio, UI toolkit or third-party package
is added. Original icon artwork is generated in this repository.

- SDK 10.0.404: Microsoft official builds archive, previously approved repository-local
  installation, pinned in global.json. Microsoft .NET Library license and third-party
  notices ship alongside it. SDK SHA-512 is recorded in install-local-sdk.ps1.
- Runtime packs for self-contained win-x64 publication: Microsoft.NETCore.App.Runtime.win-x64
  and Microsoft.WindowsDesktop.App.Runtime.win-x64, version 10.0.15 in this package,
  selected at the installed SDK's servicing version and recorded in the generated
  runtimeconfig/deps files. Retrieved from https://api.nuget.org/v3/index.json into
  .tools/packages only. Distribution includes .NET license and third-party notices.
- Windows APIs and installed .NET Framework compiler/runtime are platform components.
  Setup/uninstall target the installed .NET Framework 4.x available on supported Windows.
- No application repository distribution license has been selected by the owner.
  Local packaging does not grant public distribution rights or authorize publishing.

Primary API references:
- https://learn.microsoft.com/windows/win32/coreaudio/loopback-recording
- https://learn.microsoft.com/windows/win32/api/audiosessiontypes/ne-audiosessiontypes-audclnt_streamflags
- https://learn.microsoft.com/windows/win32/api/mmdeviceapi/nf-mmdeviceapi-activateaudiointerfaceasync
- https://learn.microsoft.com/windows/win32/api/audioclientactivationparams/ns-audioclientactivationparams-audioclient_activation_params
- https://learn.microsoft.com/dotnet/desktop/winforms/overview/

No downloaded sample source or library implementation was copied into the application.
