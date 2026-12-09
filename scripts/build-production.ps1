$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$dotnet = Join-Path $root '.tools\dotnet\dotnet.exe'
if (!(Test-Path -LiteralPath $dotnet)) { throw 'Repository-local .NET SDK missing. See production build instructions; installation requires approval.' }
$env:DOTNET_CLI_HOME = Join-Path $root '.tools\cli-home'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
$env:NUGET_PACKAGES = Join-Path $root '.tools\packages'
Push-Location $root
try {
    & $dotnet restore OmniAudio.csproj --configfile NuGet.Config -p:NuGetAudit=false --nologo
    if ($LASTEXITCODE -ne 0) { throw "Production restore failed: $LASTEXITCODE" }
    & $dotnet build OmniAudio.csproj -c Release -o build\production --no-restore --nologo
    if ($LASTEXITCODE -ne 0) { throw "Production build failed: $LASTEXITCODE" }
} finally { Pop-Location }
