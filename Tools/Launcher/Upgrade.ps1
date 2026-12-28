[CmdletBinding()]
param([string]$PreviousProject,[string]$Unity)
$ErrorActionPreference='Stop'
$project=(Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$version=((Get-Content -LiteralPath "$project/ProjectSettings/ProjectVersion.txt" -First 1) -split ' ')[1]
if (!$Unity) { $Unity="$env:ProgramFiles/Unity/Hub/Editor/$version/Editor/Unity.exe" }
$name='UpgradeQA-'+[guid]::NewGuid().ToString('N').Substring(0,8)
$work=Join-Path $project "Builds/$name"
[void][IO.Directory]::CreateDirectory($work)
Write-Output $work
if (!$PreviousProject) {
    # The last committed release before the independent space prototype.
    $baseline='3ae0f5dbb806508cb62714f0cbf1c593702ea692'
    & git -C $project archive --format=zip "--output=$work/Old.zip" $baseline -- Assets ProjectSettings Packages
    if ($LASTEXITCODE) { throw 'Provide -PreviousProject with the previous Unity project source' }
    $PreviousProject=Join-Path $work 'Old'
    Expand-Archive -LiteralPath "$work/Old.zip" -DestinationPath $PreviousProject
}
$PreviousProject=(Resolve-Path -LiteralPath $PreviousProject).Path
$hasLab=Test-Path -LiteralPath "$PreviousProject/Assets/Sim/Canonical/SpatialLab.cs"
$hasField=Test-Path -LiteralPath "$PreviousProject/Assets/Sim/Canonical/ResearchLedger.cs"
$hasDirected=Test-Path -LiteralPath "$PreviousProject/Assets/Sim/Canonical/GateNetwork.cs"
$hasSideGates=$hasDirected -and (Select-String -Quiet -LiteralPath "$PreviousProject/Assets/Sim/Canonical/GateNetwork.cs" -SimpleMatch 'bool LinkSideGate(')
$builder=Get-Content -Raw -Encoding UTF8 -LiteralPath "$PSScriptRoot/WindowsBuild.cs"
$probe=Get-Content -Raw -Encoding UTF8 -LiteralPath "$PSScriptRoot/UpgradeProbe.cs"
if ($hasLab) { $probe="#define WITH_SPACE`n"+$probe }
if ($hasField) { $probe="#define WITH_FIELD`n"+$probe }
if ($hasDirected) { $probe="#define WITH_DIRECTED`n"+$probe }
if ($hasSideGates) { $probe="#define WITH_SIDE_GATES`n"+$probe }
foreach ($phase in 'Before','After') {
    $source=if ($phase -eq 'Before') { $PreviousProject } else { $project }
    $stage=Join-Path $work $phase
    [void][IO.Directory]::CreateDirectory("$stage/Assets/Editor")
    foreach ($item in 'ProjectSettings','Packages') {
        Copy-Item -LiteralPath "$source/$item" -Destination $stage -Recurse
    }
    foreach ($item in 'Game','Resources','Scenes','Sim','Tests','View') {
        Copy-Item -LiteralPath "$source/Assets/$item" -Destination "$stage/Assets" -Recurse
        Copy-Item -LiteralPath "$source/Assets/$item.meta" -Destination "$stage/Assets"
    }
    if ($phase -eq 'After') { $probe="#define CURRENT_PLAYER`n"+$probe }
    $probe | Set-Content -Encoding utf8 -LiteralPath "$stage/Assets/Game/UpgradeProbe.cs"
    $builder.Replace('"草坪碎片"',('"'+$name+'"')) | Set-Content -Encoding utf8 -LiteralPath "$stage/Assets/Editor/WindowsBuild.cs"
    $flags='-batchmode -quit -projectPath "{0}" -executeMethod WindowsBuild.Build -logFile "{0}/Build.log"' -f $stage
    $job=Start-Process -WindowStyle Hidden -PassThru -FilePath $Unity -ArgumentList $flags
    $job.WaitForExit()
    if ($job.ExitCode) { throw "Build failed. Inspect $stage/Build.log" }
    $game=Join-Path $stage 'Output/Game'
    $flags='-screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "{0}/Verify.log"' -f $stage
    # Unity's single-instance setting can exit a second player successfully before creating a log.
    foreach ($other in Get-Process -Name LawnFragments -ErrorAction SilentlyContinue) {
        if (!$other.HasExited -and !$other.WaitForExit(300000)) {
            throw "Another LawnFragments player is still active. Upgrade check was not started: $stage"
        }
    }
    $job=Start-Process -WindowStyle Hidden -PassThru -FilePath "$game/LawnFragments.exe" -WorkingDirectory $game -ArgumentList $flags
    if (!$job.WaitForExit(90000) -or $job.ExitCode -or !(Test-Path -LiteralPath "$stage/Verify.log") -or
        !(Select-String -LiteralPath "$stage/Verify.log" -Pattern "^UPGRADE complete=True product=$name") -or
        (Select-String -LiteralPath "$stage/Verify.log" -Pattern 'Exception|Shader error')) { throw "Player failed. Inspect $stage/Verify.log" }
    $cases=Select-String -LiteralPath "$stage/Verify.log" -Pattern "^UPGRADE (saved|read) "
    $count=if ($hasSideGates) {18} elseif ($hasField) {15} elseif ($hasLab) {9} else {6}
    if ($cases.Count -ne $count) { throw "Expected $count records, found $($cases.Count)" }
    Write-Output "$phase verified $count active records"
}
