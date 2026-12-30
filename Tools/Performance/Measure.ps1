[CmdletBinding()]
param([string]$Unity, [switch]$Combat, [switch]$Crowd, [ValidateRange(0,20)][int]$Endless=0, [string]$ReferenceBuild, [string]$RepeatBuild)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$stage = Join-Path $project ('Builds/Perf-' + [guid]::NewGuid().ToString('N').Substring(0,8))
$launcher = "$project/Builds/Windows/草坪碎片启动器.exe"
if (!$Crowd -and !$Combat -and !$Endless -and !(Test-Path -LiteralPath $launcher)) { throw 'Build the Windows launcher first.' }
if ([int]$Crowd.IsPresent+[int]$Combat.IsPresent+[int]($Endless -gt 0) -gt 1) { throw 'Choose one benchmark per run.' }
function Invoke-CrowdMeasurement([string]$PlayerRoot,[string]$OutputFolder,[bool]$Reference) {
    # The Windows player enforces a single instance across the isolated test builds.
    foreach ($other in Get-Process -Name LawnFragments -ErrorAction SilentlyContinue) {
        if (!$other.HasExited -and !$other.WaitForExit(300000)) {
            throw 'Another player is still active. The crowd measurement was not started.'
        }
    }
    $name=Split-Path -Leaf $PlayerRoot
    $arguments = '-gglf-crowd "'+$name+'" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "'+$OutputFolder+'/Verify.log"'
    $job = Start-Process -WindowStyle Hidden -PassThru -FilePath "$PlayerRoot/Output/Game/LawnFragments.exe" -WorkingDirectory $OutputFolder -ArgumentList $arguments
    if (!$job.WaitForExit(360000) -or $job.ExitCode) { throw "Crowd probe failed. Check $OutputFolder/Verify.log" }
    $results = Select-String -Path "$OutputFolder/Verify.log" -Pattern '^CROWD '
    $results.Line
    $shadows=Select-String -Path "$OutputFolder/Verify.log" -Pattern '^SHADOW '
    if (@($shadows).Count -ne 1) { throw 'Missing quality switch test' }
    $shadows.Line
    if ($shadows.Line -notmatch 'ok=True') {
        if (!$Reference) { throw 'Invalid shadow update after change of detail' }
        Write-Warning "Reference $PlayerRoot failed the new shadow test. Keep these numbers separate from a passing player."
    }
    if ($results.Count -ne 4 -or (Select-String -Path "$OutputFolder/Verify.log" -Pattern 'Exception|ReadPixels was|Shader error')) { throw 'Incomplete crowd run' }
    if (!(Select-String -LiteralPath "$OutputFolder/Verify.log" -Pattern '^BENCHMARK version=\S+ title=hidden')) {
        throw 'The benchmark did not finish the normal transition.'
    }
}
if ($RepeatBuild) {
    $base=(Resolve-Path -LiteralPath $RepeatBuild).Path
    if (!$Crowd -or $ReferenceBuild -or (Split-Path -Parent $base) -ne (Join-Path $project 'Builds') -or
        (Split-Path -Leaf $base) -notmatch '^Perf-[a-f0-9]{8}$') {
        throw 'Use -Crowd -RepeatBuild Builds/Perf-xxxxxxxx with a completed local measurement.'
    }
    foreach ($path in "$project/Builds",$base,"$base/Output","$base/Output/Game","$base/Output/Game/LawnFragments.exe") {
        if ((Get-Item -LiteralPath $path).LinkType) { throw "Unexpected linked player path: $path" }
    }
    $prior=Select-String -LiteralPath "$base/Verify.log" -Pattern '^SHADOW '
    if (@($prior).Count -ne 1 -or !(Test-Path -LiteralPath "$base/Assets/Game/CrowdProbe.cs") -or
        !(Select-String -LiteralPath "$base/Verify.log" -Pattern '^BENCHMARK version=\S+ title=hidden')) {
        throw 'The first measurement must include the scene and shadow checks.'
    }
    $repeat=Join-Path $base ('Repeat-'+[guid]::NewGuid().ToString('N').Substring(0,8))
    [void](New-Item -ItemType Directory -Path $repeat)
    Write-Output $repeat
    Invoke-CrowdMeasurement $base $repeat ($prior.Line -match 'ok=False')
    if ((Select-String -LiteralPath "$repeat/Verify.log" -Pattern '^SHADOW ').Line -ne $prior.Line) {
        throw 'Shadow counts changed when replaying the same crowd player.'
    }
    & node "$PSScriptRoot/CompareCrowd.mjs" $base $repeat
    if ($LASTEXITCODE) { throw 'Different workloads in the repeated crowd measurement' }
    return
}
$source=$project
if ($ReferenceBuild) {
    $source=(Resolve-Path -LiteralPath $ReferenceBuild).Path
    if ((!$Crowd -and !$Endless) -or (Split-Path -Parent $source) -ne (Join-Path $project 'Builds') -or
        (Split-Path -Leaf $source) -notmatch '^LaunchBuild-[a-f0-9]{8}$' -or (Get-Item -LiteralPath $source).LinkType) {
        throw 'For -Crowd or -Endless comparisons select a local Builds/LaunchBuild-xxxxxxxx source snapshot.'
    }
}
if (!$Unity) {
    $version = ((Get-Content "$project/ProjectSettings/ProjectVersion.txt" -First 1) -split ' ')[1]
    $Unity = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
}
Write-Output $stage
[void](New-Item -ItemType Directory -Path $stage)
foreach ($item in 'Assets','Packages','ProjectSettings'){
    Copy-Item -LiteralPath "$source/$item" -Destination $stage -Recurse
}
[void][IO.Directory]::CreateDirectory("$stage/Assets/Editor")
Copy-Item -LiteralPath "$PSScriptRoot/ProbeScene.cs" -Destination "$stage/Assets/Game"
$build = Get-Content -Raw "$project/Tools/Launcher/WindowsBuild.cs" -Encoding UTF8
$name = Split-Path $stage -Leaf
if ($Crowd) { $build=$build.Replace('PlayerSettings.SplashScreen.show = false;', 'PlayerSettings.SplashScreen.show = false; PlayerSettings.enableFrameTimingStats = true;') }
$build.Replace('"草坪碎片"', ('"'+$name+'"')) | Set-Content -Encoding UTF8 "$stage/Assets/Editor/WindowsBuild.cs"
if ($Crowd) {
    Copy-Item -LiteralPath "$PSScriptRoot/CrowdProbe.cs" -Destination "$stage/Assets/Game"
} elseif ($Combat -or $Endless) {
    $probe=if ($Endless) { 'EndlessProbe.cs' } else { 'CombatProbe.cs' }
    Copy-Item -LiteralPath "$PSScriptRoot/$probe" -Destination "$stage/Assets/Game"
    Copy-Item -LiteralPath "$project/Tools/Headless/Program.cs" -Destination "$stage/Assets/Game/BattlePolicy.cs"
} else {
    Copy-Item -LiteralPath "$PSScriptRoot/FrameProbe.cs" -Destination "$stage/Assets/Game"
}
$arguments = '-batchmode -quit -projectPath "{0}" -executeMethod WindowsBuild.Build -logFile "{0}/Build.log"' -f $stage
$job = Start-Process -WindowStyle Hidden -PassThru -FilePath $Unity -ArgumentList $arguments
$job.WaitForExit()
if ($job.ExitCode) { throw "Build failed. Check $stage/Build.log" }
if ($Crowd) {
    Invoke-CrowdMeasurement $stage $stage ([bool]$ReferenceBuild)
    return
}
if ($Endless) {
    $arguments = '-gglf-endless "'+$name+'" '+$Endless+' -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "'+$stage+'/Verify.log"'
    $job = Start-Process -WindowStyle Hidden -PassThru -FilePath "$stage/Output/Game/LawnFragments.exe" -WorkingDirectory $stage -ArgumentList $arguments
    & "$PSScriptRoot/WatchEndless.ps1" -Player $job -Stage $stage -Rounds $Endless
    if ($job.ExitCode) { throw "Endless probe failed. Check $stage/Verify.log" }
    $results = Select-String -Path "$stage/Verify.log" -Pattern '^ENDLESS '
    $results.Line
    if ($results.Count -ne $Endless+2 -or (Select-String -Path "$stage/Verify.log" -Pattern 'Exception|Shader error')) {
        throw "Incomplete endurance run. Check $stage/Verify.log"
    }
    & node "$PSScriptRoot/Endless.mjs" $stage
    if ($LASTEXITCODE) { throw 'Endurance report mismatch' }
    return
}
if ($Combat) {
    $arguments = '-gglf-combat "'+$name+'" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "'+$stage+'/Verify.log"'
    $job = Start-Process -WindowStyle Hidden -PassThru -FilePath "$stage/Output/Game/LawnFragments.exe" -WorkingDirectory $stage -ArgumentList $arguments
    if (!$job.WaitForExit(300000) -or $job.ExitCode) { throw "Combat probe failed. Check $stage/Verify.log" }
    $results = Select-String -Path "$stage/Verify.log" -Pattern '^COMBAT '
    $results.Line
    if ($results.Count -ne 4 -or !(Test-Path "$stage/Frames.csv") -or !(Test-Path "$stage/Waves.txt") -or
        (Select-String -Path "$stage/Verify.log" -Pattern 'Exception|Shader error')) { throw 'Incomplete combat run' }
    return
}
Copy-Item -LiteralPath $launcher -Destination "$stage/Output/Measure.exe"
$job = Start-Process -WindowStyle Hidden -PassThru -FilePath "$stage/Output/Measure.exe" -WorkingDirectory $stage -ArgumentList '--check'
if (!$job.WaitForExit(60000) -or $job.ExitCode) { throw "Probe failed. Check $stage/Verify.log" }
$results = Select-String -Path "$stage/Verify.log" -Pattern '^PROBE '
$results.Line
if ($results.Count -ne 3) { throw 'Incomplete measurement' }
