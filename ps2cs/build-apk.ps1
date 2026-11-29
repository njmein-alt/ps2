# build-apk.ps1 - builds the Android APK in Unity batch mode (see unity/Assets/Editor/Ps2Build.cs).
#
#   powershell -ExecutionPolicy Bypass -File ps2cs\build-apk.ps1 [-Unity <path to Unity.exe>]
#
# The APK goes to unity\Builds\ps2.apk (not in git). Install it with  adb install -r unity\Builds\ps2.apk
# or copy it to the phone and open it there.
param([string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.0.62f1\Editor\Unity.exe")
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'unity\Builds'
New-Item -ItemType Directory -Force $out | Out-Null
Remove-Item "$out\build.txt" -ErrorAction SilentlyContinue
$log = Join-Path $out 'build.log'
$p = Start-Process $Unity -ArgumentList '-batchmode', '-quit', '-projectPath', "`"$root\unity`"", '-buildTarget', 'Android',
    '-executeMethod', 'PhantasyStar2.EditorTools.Ps2Build.Android', '-logFile', "`"$log`"" -PassThru
$null = $p.Handle
if (-not $p.WaitForExit(3600000)) { Write-Host 'the build did not finish in an hour'; $p.Kill() }
Select-String -Path $log -Pattern 'error CS|Error building|BuildFailedException' | Select-Object -First 10 | ForEach-Object { $_.Line }
if (Test-Path "$out\build.txt") { Get-Content "$out\build.txt" } else { Write-Host "no build result: see $log" }
