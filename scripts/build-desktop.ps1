$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$dotnet = Join-Path $root '.tools\dotnet\dotnet.exe'
$env:DOTNET_CLI_HOME = Join-Path $root '.tools\cli-home'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:NUGET_PACKAGES = Join-Path $root '.tools\packages'
Push-Location $root
try {
    & $dotnet restore app\OmniAudio.Desktop.csproj --configfile NuGet.Config -p:NuGetAudit=false --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Desktop restore failed' }
    & $dotnet build app\OmniAudio.Desktop.csproj -c Release -o build\desktop --no-restore --nologo
    if ($LASTEXITCODE -ne 0) { throw 'Desktop build failed' }
} finally { Pop-Location }
