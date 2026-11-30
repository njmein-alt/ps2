# build-win.ps1 - builds the Windows version in Unity batch mode (see unity/Assets/Editor/Ps2Build.cs).
#
#   powershell -ExecutionPolicy Bypass -File ps2cs\build-win.ps1 [-Unity <path to Unity.exe>]
#
# It goes to unity\Builds\win\ (not in git): run ps2.exe there, with its ps2_Data folder beside it.
# A wide window (1600 x 900, resizable), fill screen on at the first start.
param([string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.0.62f1\Editor\Unity.exe")
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'unity\Builds\win'
New-Item -ItemType Directory -Force $out | Out-Null
Remove-Item "$out\build.txt" -ErrorAction SilentlyContinue
$log = Join-Path $root 'unity\Builds\build-win.log'
$p = Start-Process $Unity -ArgumentList '-batchmode', '-quit', '-projectPath', "`"$root\unity`"", '-buildTarget', 'Win64',
    '-executeMethod', 'PhantasyStar2.EditorTools.Ps2Build.Windows', '-logFile', "`"$log`"" -PassThru
$null = $p.Handle
if (-not $p.WaitForExit(3600000)) { Write-Host 'the build did not finish in an hour'; $p.Kill() }
Select-String -Path $log -Pattern 'error CS|Error building|BuildFailedException' | Select-Object -First 10 | ForEach-Object { $_.Line }
if (Test-Path "$out\build.txt") { Get-Content "$out\build.txt" } else { Write-Host "no build result: see $log" }
