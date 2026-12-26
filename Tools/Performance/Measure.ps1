[CmdletBinding()]
param([string]$Unity, [switch]$Combat)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$stage = Join-Path $project ('Builds/Perf-' + [guid]::NewGuid().ToString('N').Substring(0,8))
$launcher = "$project/Builds/Windows/草坪碎片启动器.exe"
if (!(Test-Path -LiteralPath $launcher)) { throw 'Build the Windows launcher first.' }
if (!$Unity) {
    $version = ((Get-Content "$project/ProjectSettings/ProjectVersion.txt" -First 1) -split ' ')[1]
    $Unity = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
}
Write-Output $stage
[void](New-Item -ItemType Directory -Path $stage)
foreach ($item in 'Assets','Packages','ProjectSettings'){
    Copy-Item -LiteralPath "$project/$item" -Destination $stage -Recurse
}
[void][IO.Directory]::CreateDirectory("$stage/Assets/Editor")
$build = Get-Content -Raw "$project/Tools/Launcher/WindowsBuild.cs" -Encoding UTF8
$name = Split-Path $stage -Leaf
$build.Replace('"草坪碎片"', ('"'+$name+'"')) | Set-Content -Encoding UTF8 "$stage/Assets/Editor/WindowsBuild.cs"
if ($Combat) {
    Copy-Item -LiteralPath "$PSScriptRoot/CombatProbe.cs" -Destination "$stage/Assets/Game"
    Copy-Item -LiteralPath "$project/Tools/Headless/Program.cs" -Destination "$stage/Assets/Game/BattlePolicy.cs"
} else {
    Copy-Item -LiteralPath "$PSScriptRoot/FrameProbe.cs" -Destination "$stage/Assets/Game"
}
$arguments = '-batchmode -quit -projectPath "{0}" -executeMethod WindowsBuild.Build -logFile "{0}/Build.log"' -f $stage
$job = Start-Process -WindowStyle Hidden -PassThru -FilePath $Unity -ArgumentList $arguments
$job.WaitForExit()
if ($job.ExitCode) { throw "Build failed. Check $stage/Build.log" }
if ($Combat) {
    $arguments = '-gglf-combat "'+$name+'" -logFile "'+$stage+'/Verify.log"'
    $job = Start-Process -WindowStyle Hidden -PassThru -FilePath "$stage/Output/Game/LawnFragments.exe" -WorkingDirectory $stage -ArgumentList $arguments
    if (!$job.WaitForExit(300000) -or $job.ExitCode) { throw "Combat probe failed. Check $stage/Verify.log" }
    $results = Select-String -Path "$stage/Verify.log" -Pattern '^COMBAT '
    $results.Line
    if ($results.Count -ne 4 -or !(Test-Path "$stage/Frames.csv")) { throw 'Incomplete combat run' }
    return
}
Copy-Item -LiteralPath $launcher -Destination "$stage/Output/Measure.exe"
$job = Start-Process -WindowStyle Hidden -PassThru -FilePath "$stage/Output/Measure.exe" -WorkingDirectory $stage -ArgumentList '--check'
if (!$job.WaitForExit(60000) -or $job.ExitCode) { throw "Probe failed. Check $stage/Verify.log" }
$results = Select-String -Path "$stage/Verify.log" -Pattern '^PROBE '
$results.Line
if ($results.Count -ne 3) { throw 'Incomplete measurement' }
