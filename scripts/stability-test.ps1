param(
    [int]$ContinuousSeconds = 30,
    [int]$RapidCycles = 5,
    [switch]$NonSilent
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$desktopExe = Join-Path $root 'dist\OmniAudio\OmniAudio.Desktop.exe'
$cliExe = Join-Path $root 'build\production\OmniAudio.exe'
$env:DOTNET_ROOT = Join-Path $root '.tools\dotnet'
$sourceId = 'default'
$outputId = '{0.0.0.00000000}.{a022b902-7ab5-430d-acfe-1617ddd97e68}'

if (-not (Test-Path $desktopExe)) { throw "Missing $desktopExe. Run scripts/package.ps1 first." }
if (-not (Test-Path $cliExe)) { throw "Missing $cliExe. Run scripts/build-production.ps1 first." }

Write-Host "=== OmniAudio v0.4.0 Reproducible Stability & Performance Suite ==="
Write-Host ("UTC: {0}" -f [DateTime]::UtcNow.ToString('O'))

# 1. Desktop self-test & smoke-test
$pSelf = Start-Process -FilePath $desktopExe -ArgumentList '--self-test' -Wait -PassThru
if ($pSelf.ExitCode -ne 0) { throw "Desktop --self-test failed with $($pSelf.ExitCode)" }
Write-Host ("Desktop --self-test: PASS (exit={0})" -f $pSelf.ExitCode)
Get-Content (Join-Path $root 'dist\OmniAudio\desktop-tests.txt')

$pSmoke = Start-Process -FilePath $desktopExe -ArgumentList '--smoke-test' -Wait -PassThru
if ($pSmoke.ExitCode -ne 0) { throw "Desktop --smoke-test failed with $($pSmoke.ExitCode)" }
Write-Host ("Desktop --smoke-test: PASS (exit={0})" -f $pSmoke.ExitCode)

# 2. Desktop UI Memory & CPU Benchmark (Startup, Idle, Minimized)
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class Win32Helper {
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
}
"@

Get-Process OmniAudio.Desktop -ErrorAction SilentlyContinue | Stop-Process -Force
$p = Start-Process -FilePath $desktopExe -PassThru
Start-Sleep -Seconds 2
$p.Refresh()
$cpu2 = $p.TotalProcessorTime.TotalSeconds
Write-Host ("UI Startup (2s): WS={0:N1} MB | Private={1:N1} MB | CPU={2:N3}s | Handles={3}" -f ($p.WorkingSet64/1MB), ($p.PrivateMemorySize64/1MB), $cpu2, $p.HandleCount)

Start-Sleep -Seconds 5
$p.Refresh()
$cpu7 = $p.TotalProcessorTime.TotalSeconds
Write-Host ("UI Idle (+5s):   WS={0:N1} MB | Private={1:N1} MB | CPU={2:N3}s (delta={3:N3}s) | Handles={4}" -f ($p.WorkingSet64/1MB), ($p.PrivateMemorySize64/1MB), $cpu7, ($cpu7 - $cpu2), $p.HandleCount)

Start-Sleep -Seconds 5
$p.Refresh()
$cpu12 = $p.TotalProcessorTime.TotalSeconds
Write-Host ("UI Idle (+10s):  WS={0:N1} MB | Private={1:N1} MB | CPU={2:N3}s (delta={3:N3}s) | Handles={4}" -f ($p.WorkingSet64/1MB), ($p.PrivateMemorySize64/1MB), $cpu12, ($cpu12 - $cpu7), $p.HandleCount)

if ($p.MainWindowHandle -ne [IntPtr]::Zero) {
    [void][Win32Helper]::ShowWindow($p.MainWindowHandle, 6) # SW_MINIMIZE
}
Start-Sleep -Seconds 5
$p.Refresh()
$cpuMin = $p.TotalProcessorTime.TotalSeconds
Write-Host ("UI Minimized (+5s): WS={0:N1} MB | Private={1:N1} MB | CPU={2:N3}s (delta={3:N3}s) | Handles={4}" -f ($p.WorkingSet64/1MB), ($p.PrivateMemorySize64/1MB), $cpuMin, ($cpuMin - $cpu12), $p.HandleCount)

$p.CloseMainWindow() | Out-Null
if (-not $p.WaitForExit(3000)) { $p | Stop-Process -Force }
Start-Sleep -Milliseconds 200
$leftover = @(Get-Process OmniAudio.Desktop -ErrorAction SilentlyContinue)
Write-Host ("UI Shutdown: leftover processes={0}" -f $leftover.Count)

# 3. Rapid routing start/stop cycles
Write-Host "=== Rapid Start/Stop Cycles ($RapidCycles x 2s) ==="
for ($i = 1; $i -le $RapidCycles; $i++) {
    $out = & $cliExe --route --source $sourceId --outputs $outputId --seconds 2 2>&1
    $code = $LASTEXITCODE
    if ($code -ne 0) {
        $out | ForEach-Object { Write-Host $_ }
        throw "Rapid cycle $i failed with exit code $code"
    }
    $summary = ($out | Select-String -Pattern 'Captured frames|ROUTE').Line -join ' | '
    Write-Host ("Cycle {0}/{1}: exit={2} | {3}" -f $i, $RapidCycles, $code, $summary)
}

# 4. Continuous live routing stability run
Write-Host ("=== Continuous Live Routing ({0} s, NonSilent={1}) ===" -f $ContinuousSeconds, $NonSilent.IsPresent)
$logOut = Join-Path $env:TEMP 'omniaudio-continuous-out.txt'
$logErr = Join-Path $env:TEMP 'omniaudio-continuous-err.txt'
$wav = Join-Path $env:TEMP 'omniaudio-stability-tone.wav'
Remove-Item $logOut, $logErr, $wav -ErrorAction SilentlyContinue
$sp = $null
if ($NonSilent) {
    $sr = 48000; $n = $sr; $amp = [int16](32767 * 0.02)
    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter($ms)
    $bw.Write([Text.Encoding]::ASCII.GetBytes('RIFF'))
    $bw.Write([int32](36 + $n * 4))
    $bw.Write([Text.Encoding]::ASCII.GetBytes('WAVEfmt '))
    $bw.Write([int32]16); $bw.Write([int16]1); $bw.Write([int16]2); $bw.Write([int32]$sr); $bw.Write([int32]($sr * 4)); $bw.Write([int16]4); $bw.Write([int16]16)
    $bw.Write([Text.Encoding]::ASCII.GetBytes('data'))
    $bw.Write([int32]($n * 4))
    for ($i = 0; $i -lt $n; $i++) {
        $s = [int16]([Math]::Round($amp * [Math]::Sin(2.0 * [Math]::PI * 440.0 * $i / $sr)))
        $bw.Write($s); $bw.Write($s)
    }
    [IO.File]::WriteAllBytes($wav, $ms.ToArray()); $bw.Dispose(); $ms.Dispose()
    $sp = New-Object System.Media.SoundPlayer($wav)
    $sp.PlayLooping()
}
try {
    $proc = Start-Process -FilePath $cliExe -ArgumentList "--route --source $sourceId --outputs $outputId --seconds $ContinuousSeconds" -RedirectStandardOutput $logOut -RedirectStandardError $logErr -PassThru
    $null = $proc.Handle
    $samples = 0
    while (-not $proc.HasExited) {
        Start-Sleep -Seconds 5
        if (-not $proc.HasExited) {
            $proc.Refresh()
            $samples++
            Write-Host ("Engine sample {0} ({1}s): WS={2:N1} MB | Private={3:N1} MB | CPU={4:N3}s | Handles={5}" -f $samples, ($samples * 5), ($proc.WorkingSet64/1MB), ($proc.PrivateMemorySize64/1MB), $proc.TotalProcessorTime.TotalSeconds, $proc.HandleCount)
        }
    }
    $proc.WaitForExit()
    Write-Host ("Continuous run exited: code={0}" -f $proc.ExitCode)
    if (Test-Path $logOut) { Get-Content $logOut | Select-Object -Last 8 }
    if (Test-Path $logErr) { Get-Content $logErr }
    if ($proc.ExitCode -ne 0) { throw "Continuous live routing failed with exit code $($proc.ExitCode)" }
} finally {
    if ($sp -ne $null) { $sp.Stop(); $sp.Dispose() }
    Remove-Item $logOut, $logErr, $wav -ErrorAction SilentlyContinue
}

Write-Host "=== STABILITY SUITE COMPLETE ==="
