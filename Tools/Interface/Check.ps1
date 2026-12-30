[CmdletBinding()]
param([string]$Unity, [switch]$Preview, [switch]$Transition, [switch]$Field, [switch]$Heads,
      [switch]$Space, [switch]$RecordSpace, [switch]$Frontier, [switch]$Journey, [switch]$DirectPlayer)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$stage = Join-Path $project ('Builds/RailQA-' + [guid]::NewGuid().ToString('N').Substring(0,8))
$launcher = "$project/Builds/Windows/草坪碎片启动器.exe"
if ($RecordSpace) { $Space = $true }
if ([int]$Space.IsPresent + [int]$Frontier.IsPresent + [int]$Journey.IsPresent + [int]($Preview -or $Transition -or $Heads -or $Field) -gt 1) {
    throw 'Choose one of -Space, -Frontier, -Journey or the ordinary rail/film checks.'
}
$capture = $Preview -or $Transition -or $Heads -or $Field
if ($DirectPlayer -and $Journey) { throw 'The three-start journey requires its separate launcher checks.' }
if (!$Space -and !$Frontier -and !$DirectPlayer -and !(Test-Path -LiteralPath $launcher)) { throw 'Build the Windows launcher first.' }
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
$probe = if ($Journey) { 'JourneyCheck.cs' } elseif ($Frontier) { 'FrontierCheck.cs' } elseif ($Space) { 'SpaceCheck.cs' } else { 'RailCheck.cs' }
if ($Journey) { Copy-Item -LiteralPath "$project/Tools/Headless/Program.cs" -Destination "$stage/Assets/Game/BattlePolicy.cs" }
Copy-Item -LiteralPath "$PSScriptRoot/$probe" -Destination "$stage/Assets/Game"
$arguments = '-batchmode -quit -projectPath "{0}" -executeMethod WindowsBuild.Build -logFile "{0}/Build.log"' -f $stage
$job = Start-Process -WindowStyle Hidden -PassThru -FilePath $Unity -ArgumentList $arguments
$job.WaitForExit()
if ($job.ExitCode) { throw "Build failed. Check $stage/Build.log" }
$game = "$stage/Output/Game"
# The single-instance check runs before Unity opens Verify.log, even for
# different test product names. Leave any existing game or QA player alone.
foreach ($other in Get-Process -Name LawnFragments -ErrorAction SilentlyContinue) {
    if (!$other.HasExited -and !$other.WaitForExit(300000)) {
        throw "Another LawnFragments player is still active. UI check was not started: $stage"
    }
}
if ($Journey) {
    Copy-Item -LiteralPath $launcher -Destination "$stage/Output/ReviewLauncher.exe"
    for ($pass=1; $pass -le 3; $pass++) {
        Set-Content -LiteralPath "$game/Journey.txt" -Value $pass -Encoding ascii
        $test=Join-Path $stage "Start$pass"
        [void][IO.Directory]::CreateDirectory($test)
        $job=Start-Process -WindowStyle Hidden -PassThru -FilePath "$stage/Output/ReviewLauncher.exe" -WorkingDirectory $test -ArgumentList '--check'
        if (!$job.WaitForExit(65000) -or $job.ExitCode) { throw "Journey $pass failed. Check $test/Verify.log" }
        $check=Select-String -Path "$test/Verify.log" -Pattern "^JOURNEY stage=$pass ok=True"
        if (!$check -or (Select-String -Path "$test/Verify.log" -Pattern 'Exception|Shader error|Journey failed')) {
            throw "Incomplete campaign. Check $test/Verify.log"
        }
        $check.Line
    }
    return
}
if ($Frontier) {
    Copy-Item -LiteralPath "$PSScriptRoot/WebRecords.json" -Destination $game
    $arguments = '-screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "{0}/Verify.log"' -f $stage
    $job = Start-Process -WindowStyle Hidden -PassThru -FilePath "$game/LawnFragments.exe" -WorkingDirectory $game -ArgumentList $arguments
    if (!$job.WaitForExit(240000) -or $job.ExitCode) { throw "Frontier check failed. Check $stage/Verify.log" }
    $check = Select-String -Path "$stage/Verify.log" -Pattern '^FRONTIER ok=True'
    if (!$check -or (Select-String -Path "$stage/Verify.log" -Pattern 'Exception|ReadPixels was|Shader error|FRONTIER fail')) {
        throw "Frontier probe failed. Check $stage/Verify.log"
    }
    $check.Line
    return
}
if ($Space) {
    # Run directly because the full three-wave recording exceeds the launcher's smoke test timeout.
    $arguments = '-screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "{0}/Verify.log"' -f $stage
    if ($RecordSpace) {
        $ffmpeg=Get-Command ffmpeg.exe -CommandType Application -ErrorAction Stop | Select-Object -First 1
        $ffprobe=Get-Command ffprobe.exe -CommandType Application -ErrorAction Stop | Select-Object -First 1
        $arguments+=' -space-encoder "'+$ffmpeg.Source+'"'
    }
    $job = Start-Process -WindowStyle Hidden -PassThru -FilePath "$game/LawnFragments.exe" -WorkingDirectory $game -ArgumentList $arguments
    if (!$job.WaitForExit(300000) -or $job.ExitCode) { throw "Space check failed. Check $stage/Verify.log" }
    $check = Select-String -Path "$stage/Verify.log" -Pattern '^SPACE ok=True'
    if (!$check -or (Select-String -Path "$stage/Verify.log" -Pattern 'Exception|ReadPixels was|Shader error|SPACE fail')) {
        throw "Space probe failed. Check $stage/Verify.log"
    }
    $check.Line
    if ($RecordSpace) {
        if ($check.Line -notmatch 'frames=(\d+)') { throw 'Missing captured frame count' }
        $frames=[int]$Matches[1]
        $info=& $ffprobe.Source -v error -select_streams v:0 -show_entries stream=width,height,nb_frames,avg_frame_rate -of json "$game/Space.mp4" | ConvertFrom-Json
        $video=$info.streams[0]
        if ($LASTEXITCODE -or $frames -lt 1 -or [int]$video.nb_frames -ne $frames -or $video.width -ne 1280 -or
            $video.height -ne 720 -or $video.avg_frame_rate -ne '30/1') { throw 'Incorrect space recording format or missing frames' }
        Copy-Item -LiteralPath "$game/Space.mp4" -Destination "$stage/Space.mp4"
        Write-Output "$stage/Space.mp4"
    }
    return
}
if ($Transition) { [void](New-Item -ItemType File -Path "$game/Transition.flag") }
if ($Heads) { [void](New-Item -ItemType File -Path "$game/Heads.flag") }
if ($Field) { [void](New-Item -ItemType File -Path "$game/Field.flag") }
if ($Preview) {
    [void](New-Item -ItemType File -Path "$game/Preview.flag")
}
if ($DirectPlayer) {
    # This test covers the Unity player and in-game HUD only.
    $arguments = '-gglf-check -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "{0}/Verify.log"' -f $stage
    $job = Start-Process -WindowStyle Hidden -PassThru -FilePath "$game/LawnFragments.exe" -WorkingDirectory $game -ArgumentList $arguments
    if (!$job.WaitForExit(300000) -or $job.ExitCode) { throw "Game check failed. Inspect $stage/Verify.log" }
} else {
    Copy-Item -LiteralPath $launcher -Destination "$stage/Output/ReviewLauncher.exe"
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $job = Start-Process -WindowStyle Hidden -PassThru -FilePath "$stage/Output/ReviewLauncher.exe" -WorkingDirectory $stage -ArgumentList '--check'
    if (!$job.WaitForExit(65000)) { throw "Launcher stalled. Check $stage/Verify.log" }
    if ($job.ExitCode) {
        # Only the 40 s startup timeout may hand off to a still-running capture.
        # A failed launch, another player's window or a failed probe must not pass.
        $playerPath = (Get-Item -LiteralPath "$game/LawnFragments.exe").FullName
        $player = Get-Process -Name LawnFragments -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $playerPath }
        if (!$capture -or $timer.ElapsedMilliseconds -lt 40000 -or @($player).Count -ne 1) {
            throw "UI check failed with exit code $($job.ExitCode). Check $stage/Verify.log"
        }
        if (!$player.WaitForExit(300000) -or $player.ExitCode) { throw "Capture failed. Check $stage/Verify.log" }
    }
}
$check = Select-String -Path "$stage/Verify.log" -Pattern '^CHECK rail=True'
if (!$check) { throw "Missing UI result in $stage/Verify.log" }
if (Select-String -Path "$stage/Verify.log" -Pattern 'Exception|ReadPixels was|RAIL ok=False') { throw 'Invalid frame or input' }
foreach ($key in 'Touch pin','Minimap moving','Minimap live') {
    if (!(Select-String -Path "$stage/Verify.log" -Pattern "^$key.*=True")) { throw "Missing input or minimap result: $key" }
}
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
