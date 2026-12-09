$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'Requires the Windows .NET Framework 4.x x64 C# compiler. No software is installed by this script.' }
$output = Join-Path $root 'build'
New-Item -ItemType Directory -Force -Path $output | Out-Null
$sources = @(Get-ChildItem (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object FullName)
& $compiler /nologo /target:exe /platform:x64 /optimize+ /warn:4 /warnaserror+ "/out:$output\OmniAudio.Probe.exe" $sources
if ($LASTEXITCODE -ne 0) { throw "Build failed: $LASTEXITCODE" }
Write-Output 'BUILD PASS: build\OmniAudio.Probe.exe (x64, C# 5, .NET Framework 4.x)'
