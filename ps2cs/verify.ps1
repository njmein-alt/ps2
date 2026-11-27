# verify.ps1 - checks the C# engine against the results recorded from the original C version.
#
# Runs the ported test program and the trace scenarios inside Unity (batch mode), then compares
# them with ps2cs/golden/: every 50th line and the last line of each run, as recorded from the
# C version on 2026-11-26 before it was removed. Each line holds a hash of the whole game state
# and of every hook call so far, so a change in behaviour shows up as a mismatch.
#
#   powershell -ExecutionPolicy Bypass -File ps2cs\verify.ps1 [-Unity <path to Unity.exe>]
#
# The runs are fixed (12 map + 12 misc seeds at 4000 frames/steps, 4 battle seeds) because the
# golden files were recorded for exactly these.
param(
    [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.0.62f1\Editor\Unity.exe"
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$golden = Join-Path $PSScriptRoot 'golden'
$out = Join-Path $PSScriptRoot 'out'
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $out | Out-Null

$jobs = @()
foreach ($s in 1..12) { $jobs += "map $s 4000"; $jobs += "misc $s 4000" }
foreach ($s in 1..4) { $jobs += "battle $s" }

$log = Join-Path $out 'unity.log'
$p = Start-Process $Unity -ArgumentList '-batchmode', '-quit', '-projectPath', "`"$root\unity`"",
    '-executeMethod', 'PhantasyStar2.EditorTools.Ps2VerifyRunner.Batch',
    '-ps2out', "`"$out`"", '-ps2jobs', "`"$($jobs -join ';')`"", '-logFile', "`"$log`"" -PassThru
# wait for Unity itself only: -Wait would also wait for helper processes Unity can leave behind
$null = $p.Handle
$p.WaitForExit()
if ($p.ExitCode -ne 0) {
    Write-Host "Unity exited with $($p.ExitCode); see $log"
    Select-String -Path $log -Pattern 'error CS' | Select-Object -First 20 | ForEach-Object { $_.Line }
    exit 1
}

$bad = 0
foreach ($g in Get-ChildItem "$golden\*.txt") {
    $mine = Join-Path $out $g.Name
    if (-not (Test-Path $mine)) { Write-Host "MISSING $($g.Name)"; $bad++; continue }
    $lines = [IO.File]::ReadAllLines($mine)
    $want = [IO.File]::ReadAllLines($g.FullName)
    $last = [int]($want[-1].Split("`t")[0])
    $diff = $null
    foreach ($w in $want) {
        $n, $text = $w.Split("`t", 2)
        $i = [int]$n - 1
        $have = if ($i -lt $lines.Length) { $lines[$i] } else { '(missing)' }
        if ($have -cne $text) { $diff = "line $n`n   C : $text`n   C#: $have"; break }
    }
    if (-not $diff -and $lines.Length -ne $last) { $diff = "C had $last lines, C# has $($lines.Length)" }
    if ($diff) { $bad++; Write-Host "DIFF $($g.Name) at $diff" } else { Write-Host "same $($g.Name)" }
}
Write-Host "tests: $((Get-Content "$out\tests.txt" -Tail 1))"
$choice = Get-Content "$out\choices.txt" -Tail 1
Write-Host $choice
if ($choice -notmatch ', 0 failures$') { Get-Content "$out\choices.txt"; $bad++ }
$battle = Get-Content "$out\battlemenu.txt" -Tail 1
Write-Host $battle
if ($battle -notmatch ': 0 failures$') { Get-Content "$out\battlemenu.txt"; $bad++ }
$scene = Get-Content "$out\scenes.txt" -Tail 1
Write-Host $scene
if ($scene -notmatch ': 0 failures$') { Get-Content "$out\scenes.txt"; $bad++ }
$menu = Get-Content "$out\mapmenu.txt" -Tail 1
Write-Host $menu
if ($menu -notmatch ': 0 failures$') { Get-Content "$out\mapmenu.txt"; $bad++ }
if ($bad) { Write-Host "$bad check(s) failed"; exit 1 } else { Write-Host "all $((Get-ChildItem "$golden\*.txt").Count) files match the recorded results (golden\CHANGES.md lists what changed since the C version)" }
