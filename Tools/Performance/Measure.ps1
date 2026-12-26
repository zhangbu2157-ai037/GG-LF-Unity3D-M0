[CmdletBinding()]
param([string]$Unity)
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
Copy-Item -LiteralPath "$project/Tools/Launcher/WindowsBuild.cs" -Destination "$stage/Assets/Editor"
Copy-Item -LiteralPath "$PSScriptRoot/FrameProbe.cs" -Destination "$stage/Assets/Game"
$arguments = '-batchmode -quit -projectPath "{0}" -executeMethod WindowsBuild.Build -logFile "{0}/Build.log"' -f $stage
$job = Start-Process -WindowStyle Hidden -PassThru -FilePath $Unity -ArgumentList $arguments
$job.WaitForExit()
if ($job.ExitCode) { throw "Build failed. Check $stage/Build.log" }
Copy-Item -LiteralPath $launcher -Destination "$stage/Output/Measure.exe"
$job = Start-Process -WindowStyle Hidden -PassThru -FilePath "$stage/Output/Measure.exe" -WorkingDirectory $stage -ArgumentList '--check'
if (!$job.WaitForExit(60000) -or $job.ExitCode) { throw "Probe failed. Check $stage/Verify.log" }
$results = Select-String -Path "$stage/Verify.log" -Pattern '^PROBE '
$results.Line
if ($results.Count -ne 3) { throw 'Incomplete measurement' }
