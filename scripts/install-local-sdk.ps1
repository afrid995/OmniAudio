# Explicit user approval required before running. No machine-wide installation or PATH changes.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$destination = Join-Path $root '.tools\dotnet'
$archive = Join-Path $root '.tools\dotnet-sdk-10.0.404-win-x64.zip'
$expected = '330ddd2665b43cd2e428216a0d8ea1ac7bb19b5434fdc530e62010dc3b52823a620bf95489d628e1ed6f5122401793ee4887cca4a019122361a1231497f632ee'
if (Test-Path (Join-Path $destination 'dotnet.exe')) { throw 'A local SDK already exists; inspect it before replacing.' }
New-Item -ItemType Directory -Force -Path (Split-Path $archive -Parent) | Out-Null
Invoke-WebRequest -UseBasicParsing -Uri 'https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.404/dotnet-sdk-10.0.404-win-x64.zip' -OutFile $archive
if ((Get-FileHash -LiteralPath $archive -Algorithm SHA512).Hash -ine $expected) { throw 'SDK checksum mismatch; archive was not extracted.' }
Expand-Archive -LiteralPath $archive -DestinationPath $destination
& (Join-Path $destination 'dotnet.exe') --version
if ($LASTEXITCODE -ne 0) { throw 'Local SDK verification failed' }
