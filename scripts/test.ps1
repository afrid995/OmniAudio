param([switch]$Production)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$probe = Join-Path $root 'build\OmniAudio.Probe.exe'
if ($Production) {
    $probe = Join-Path $root 'build\production\OmniAudio.exe'
    $env:DOTNET_ROOT = Join-Path $root '.tools\dotnet'
    $env:DOTNET_ROOT_X64 = $env:DOTNET_ROOT
}
if (!(Test-Path -LiteralPath $probe)) { throw 'Run scripts/build.ps1 first.' }
& $probe --self-test
if ($LASTEXITCODE -ne 0) { throw 'Self-tests failed' }
& $probe --help
if ($LASTEXITCODE -ne 0) { throw 'Help smoke test failed' }
foreach ($arguments in @(@('--unknown'), @('--play'), @('--play','0,1','--seconds','0'), @('--list','--play','0,1'), @('--watch','--seconds','0'), @('--watch','--seconds','3601'), @('--watch','--play','0'), @('--route'), @('--route','--outputs','fake','--seconds','0'), @('--route','--outputs','fake','--process','-1'), @('--calibrate'), @('--calibrate','--outputs'))) {
    $ErrorActionPreference = 'Continue' # Windows PowerShell wraps expected native stderr as an ErrorRecord.
    & $probe @arguments 2>&1 | ForEach-Object { "Expected rejection: $_" }
    $ErrorActionPreference = 'Stop'
    if ($LASTEXITCODE -ne 2) { throw "Expected input error exit 2; got $LASTEXITCODE" }
}
Write-Output 'TEST PASS: offline signal/selection/format tests and CLI validation. No audio playback attempted.'
$global:LASTEXITCODE = 0
exit 0
