# story.ps1 - plays the story by script in Unity (see Ps2StoryRun.cs) and prints the end of its log.
#
#   powershell -ExecutionPolicy Bypass -File ps2cs\story.ps1 [-Unity <path to Unity.exe>]
param([string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.0.62f1\Editor\Unity.exe")
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $PSScriptRoot 'out\story'
New-Item -ItemType Directory -Force $out | Out-Null
Remove-Item "$out\story.txt" -ErrorAction SilentlyContinue
$log = Join-Path $out 'unity.log'
$p = Start-Process $Unity -ArgumentList '-batchmode', '-quit', '-projectPath', "`"$root\unity`"",
    '-executeMethod', 'PhantasyStar2.EditorTools.Ps2StoryRun.Batch', '-ps2out', "`"$out`"", '-logFile', "`"$log`"" -PassThru
$null = $p.Handle
if (-not $p.WaitForExit(2820000)) { Write-Host 'the story run did not finish in 47 minutes'; $p.Kill() }
Select-String -Path $log -Pattern 'error CS' | Sort-Object Line -Unique | Select-Object -First 10 | ForEach-Object { $_.Line }
if (Test-Path "$out\story.txt") { Get-Content "$out\story.txt" -Tail 12 }
