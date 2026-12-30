[CmdletBinding()]
param([string]$Unity, [switch]$Check)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath "$PSScriptRoot/../../..").Path
$stage = Join-Path $project ('Builds/SocketQA-' + [guid]::NewGuid().ToString('N').Substring(0,8))
if (!$Unity) {
    $version = ((Get-Content "$project/ProjectSettings/ProjectVersion.txt" -First 1) -split ' ')[1]
    $Unity = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
}
Write-Output $stage
[void][IO.Directory]::CreateDirectory($stage)
foreach ($item in 'Assets','Packages','ProjectSettings') {
    Copy-Item -LiteralPath "$project/$item" -Destination $stage -Recurse
}
Copy-Item -LiteralPath "$PSScriptRoot/ExportSkeletons.cs" -Destination "$stage/Assets/View"
$arguments = '-batchmode -nographics -quit -projectPath "{0}" -executeMethod GeneGearView.ModelFactory3D.ExportSkeletons -logFile "{0}/Test.log"' -f $stage
$job = Start-Process -WindowStyle Hidden -PassThru -FilePath $Unity -ArgumentList $arguments
$job.WaitForExit()
if ($job.ExitCode -or !(Test-Path -LiteralPath "$stage/Sockets.json")) { throw "Export failed. Check $stage/Test.log" }
$target = "$PSScriptRoot/Sockets.json"
if ($Check) {
    if ((Get-FileHash "$stage/Sockets.json").Hash -ne (Get-FileHash $target).Hash) { throw 'Blender bind points need updating.' }
} else {
    Copy-Item -LiteralPath "$stage/Sockets.json" -Destination $target
}
Write-Output "Verified $((Get-Content -Raw -Encoding utf8 $target | ConvertFrom-Json).models.Count) skeletons."
