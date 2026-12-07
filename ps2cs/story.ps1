# story.ps1 - plays the story by script in Unity (see Ps2StoryRun.cs) and prints the end of its log.
#
#   powershell -ExecutionPolicy Bypass -File ps2cs\story.ps1 [-Fair [-Resume]] [-Unity <path to Unity.exe>]
#
# -Checkpoints saves the game the first time the party reaches each map (out\story\checkpoints;
# the build plays on from one with -ps2load FILE).
# -Fair plays without cheats (Ps2StoryFair.cs) and writes to out\story-fair instead of out\story.
# Each save it makes goes to out\story-fair\fair-save.bin; -Resume starts from there. (verify.ps1
# clears ps2cs\out, saves included.) A file named stop in the output folder ends a run.
param([switch]$Fair, [switch]$Resume, [switch]$Checkpoints, [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.0.62f1\Editor\Unity.exe")
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $PSScriptRoot $(if ($Fair) { 'out\story-fair' } else { 'out\story' })
New-Item -ItemType Directory -Force $out | Out-Null
Remove-Item "$out\story.txt", "$out\stop" -ErrorAction SilentlyContinue
$log = Join-Path $out 'unity.log'
$mode = if ($Fair) { '-ps2fair' } else { '-ps2story' }
$from = if ($Fair -and $Resume) { '-ps2resume' } else { '-ps2new' }
$p = Start-Process $Unity -ArgumentList '-batchmode', '-quit', '-projectPath', "`"$root\unity`"",
    '-executeMethod', 'PhantasyStar2.EditorTools.Ps2StoryRun.Batch', '-ps2out', "`"$out`"", $mode, $from, $(if ($Checkpoints) { '-ps2checkpoints' } else { '-ps2none' }), '-logFile', "`"$log`"" -PassThru
$null = $p.Handle
$wait = if ($Fair) { 10800000 } else { 2820000 }       # 3 hours, or 47 minutes
if (-not $p.WaitForExit($wait)) { Write-Host 'the story run did not finish in time'; $p.Kill() }
Select-String -Path $log -Pattern 'error CS' | Sort-Object Line -Unique | Select-Object -First 10 | ForEach-Object { $_.Line }
if (Test-Path "$out\story.txt") { Get-Content "$out\story.txt" -Tail 12 }
