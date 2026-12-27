[CmdletBinding()]
param([string]$Unity, [switch]$Preview, [switch]$Transition, [switch]$Field, [switch]$Heads)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$stage = Join-Path $project ('Builds/RailQA-' + [guid]::NewGuid().ToString('N').Substring(0,8))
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
Copy-Item -LiteralPath "$PSScriptRoot/RailCheck.cs" -Destination "$stage/Assets/Game"
$arguments = '-batchmode -quit -projectPath "{0}" -executeMethod WindowsBuild.Build -logFile "{0}/Build.log"' -f $stage
$job = Start-Process -WindowStyle Hidden -PassThru -FilePath $Unity -ArgumentList $arguments
$job.WaitForExit()
if ($job.ExitCode) { throw "Build failed. Check $stage/Build.log" }
$game = "$stage/Output/Game"
if ($Transition) { [void](New-Item -ItemType File -Path "$game/Transition.flag") }
if ($Heads) { [void](New-Item -ItemType File -Path "$game/Heads.flag") }
if ($Field) { [void](New-Item -ItemType File -Path "$game/Field.flag") }
if ($Preview) {
    [void](New-Item -ItemType File -Path "$game/Preview.flag")
}
Copy-Item -LiteralPath $launcher -Destination "$stage/Output/ReviewLauncher.exe"
$job = Start-Process -WindowStyle Hidden -PassThru -FilePath "$stage/Output/ReviewLauncher.exe" -WorkingDirectory $stage -ArgumentList '--check'
if (!$job.WaitForExit(120000) -or $job.ExitCode) { throw "UI check failed. Check $stage/Verify.log" }
$check = Select-String -Path "$stage/Verify.log" -Pattern '^CHECK rail=True'
if (!$check) { throw "Missing UI result in $stage/Verify.log" }
if (Select-String -Path "$stage/Verify.log" -Pattern 'Exception|ReadPixels was|RAIL ok=False') { throw 'Invalid frame or input' }
foreach ($size in '1024x768','1440x600','1280x720') {
    if (!(Select-String -Path "$stage/Verify.log" -Pattern "^CORNER $size .*clear=True")) { throw "Missing resize check for $size" }
}
$check.Line
if ($Heads) {
    if (!(Select-String -Path "$stage/Verify.log" -Pattern '^HEADS count=7 mask=127')) { throw 'Incomplete volley' }
    $ffmpeg = Get-Command ffmpeg -ErrorAction Stop
    & $ffmpeg.Source -loglevel error -f rawvideo -pixel_format rgb24 -video_size 1280x720 -framerate 60 -i "$game/Heads.rgb" -vf vflip -c:v libx264 -pix_fmt yuv420p -crf 15 -movflags +faststart "$stage/Heads.mp4"
    if ($LASTEXITCODE) { throw 'Animation conversion failed' }
    Write-Output "$stage/Heads.mp4"
}
if ($Field) {
    if (!(Select-String -Path "$stage/Verify.log" -Pattern '^FIELD overlap=[1-9]')) { throw 'No overlapping waves' }
    $ffmpeg = Get-Command ffmpeg -ErrorAction Stop
    & $ffmpeg.Source -loglevel error -f rawvideo -pixel_format rgb24 -video_size 1280x720 -framerate 60 -i "$game/Field.rgb" -vf vflip -c:v libx264 -pix_fmt yuv420p -crf 15 -movflags +faststart "$stage/Field.mp4"
    if ($LASTEXITCODE) { throw 'Field conversion failed' }
    Write-Output "$stage/Field.mp4"
}
if ($Transition) {
    $ffmpeg = Get-Command ffmpeg -ErrorAction Stop
    & $ffmpeg.Source -loglevel error -f rawvideo -pixel_format rgb24 -video_size 1280x720 -framerate 60 -i "$game/Transition.rgb" -vf vflip -c:v libx264 -pix_fmt yuv420p -crf 16 -movflags +faststart "$stage/Transition.mp4"
    if ($LASTEXITCODE) { throw 'Transition conversion failed' }
}
if ($Preview) {
    $ffmpeg = Get-Command ffmpeg -ErrorAction Stop
    & $ffmpeg.Source -loglevel error -f rawvideo -pixel_format rgb24 -video_size 1280x720 -framerate 20 -i "$game/Battle.rgb" -vf vflip -c:v libx264 -pix_fmt yuv420p -crf 17 -movflags +faststart "$stage/Preview.mp4"
    if ($LASTEXITCODE) { throw 'Video conversion failed' }
    Write-Output "$stage/Preview.mp4"
}
