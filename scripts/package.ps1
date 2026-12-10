$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$dotnet = Join-Path $root '.tools\dotnet\dotnet.exe'
$env:DOTNET_CLI_HOME = Join-Path $root '.tools\cli-home'
$env:NUGET_PACKAGES = Join-Path $root '.tools\packages'
Push-Location $root
try {
    # Runtime packs must already be present. No network or system installation here.
    & $dotnet publish app\OmniAudio.Desktop.csproj -c Release -r win-x64 --self-contained true -o dist\OmniAudio -p:NuGetAudit=false --configfile NuGet.Config
    if ($LASTEXITCODE -ne 0) { throw 'Self-contained publish failed; see approved runtime-pack retrieval instructions.' }
    $compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $references = @('/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll')
    & $compiler /nologo /target:winexe /platform:x64 /warnaserror+ /define:UNINSTALL /win32icon:assets\OmniAudio.ico /out:dist\OmniAudio\Uninstall.exe @references installer\Setup.cs
    if ($LASTEXITCODE -ne 0) { throw 'Uninstaller build failed' }
    Copy-Item docs\USER_GUIDE.md,docs\KNOWN_LIMITATIONS.md,docs\DEPENDENCIES.md -Destination dist\OmniAudio
    Copy-Item .tools\dotnet\LICENSE.txt -Destination dist\OmniAudio\DOTNET-LICENSE.txt
    Copy-Item .tools\dotnet\ThirdPartyNotices.txt -Destination dist\OmniAudio\DOTNET-THIRD-PARTY-NOTICES.txt
    Compress-Archive -Path dist\OmniAudio\* -DestinationPath dist\OmniAudio-0.5.1-win-x64.zip -Force
    & $compiler /nologo /target:winexe /platform:x64 /warnaserror+ /win32icon:assets\OmniAudio.ico /out:dist\OmniAudio-Setup-0.5.1.exe /resource:dist\OmniAudio-0.5.1-win-x64.zip,payload.zip @references installer\Setup.cs
    if ($LASTEXITCODE -ne 0) { throw 'Installer build failed' }
    Get-FileHash dist\OmniAudio-0.5.1-win-x64.zip,dist\OmniAudio-Setup-0.5.1.exe -Algorithm SHA256 | ForEach-Object { "{0}  {1}" -f $_.Hash.ToLowerInvariant(), ([IO.Path]::GetFileName($_.Path)) } | Set-Content -Path dist\SHA256SUMS.txt -Encoding Ascii
} finally { Pop-Location }
