[CmdletBinding()]
param([string]$Unity,[string]$Stage,[switch]$PlayerOnly)
$ErrorActionPreference='Stop'
$project=(Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$launcher='草坪碎片启动器.exe'
if (!$Stage) {
    $build=& "$PSScriptRoot/Build.ps1" -Unity $Unity -PassThru -PlayerOnly:$PlayerOnly
    $Stage=$build.Stage
}
$Stage=(Resolve-Path -LiteralPath $Stage).Path
$builds=(Resolve-Path -LiteralPath "$project/Builds").Path
if ((Split-Path $Stage -Parent) -ne $builds -or (Split-Path $Stage -Leaf) -notmatch '^LaunchBuild-[0-9a-f]{8}$' -or
    (Get-Item -LiteralPath $Stage).LinkType -or (Get-Item -LiteralPath $builds).LinkType) {
    throw 'Expected a full isolated LaunchBuild directory in this project.'
}
Write-Output $Stage
$version=((Get-Content -LiteralPath "$project/ProjectSettings/ProjectSettings.asset" |
    Select-String '^  bundleVersion: (.+)$').Matches[0].Groups[1].Value).Trim()
if ($version -notmatch '^\d+(\.\d+){1,3}$') { throw 'Check bundleVersion' }

function Assert-EqualFile([string]$First,[string]$Second) {
    if ((Get-FileHash -LiteralPath $First).Hash -ne (Get-FileHash -LiteralPath $Second).Hash) {
        throw "File differs: $First vs $Second"
    }
}
function Get-RelativeFiles([string]$Root) {
    foreach ($file in Get-ChildItem -LiteralPath $Root -Recurse -File -Force) {
        [IO.Path]::GetRelativePath($Root,$file.FullName)
    }
}
# Compare the full input tree, including importer options, serialized GUIDs and
# the package lock. Generated editor/player probes are verified separately.
function Assert-GameInputs([string]$Source,[string]$Snapshot,[string[]]$Added=@()) {
    if (!(Test-Path -LiteralPath $Snapshot -PathType Container)) {
        throw "Missing source snapshot $Snapshot. Run Package.ps1 without -Stage for a fresh build."
    }
    $inputs=@(Get-RelativeFiles $Source)
    $compiled=@(Get-RelativeFiles $Snapshot | Where-Object { $_ -notin $Added -or $_ -in $inputs })
    $difference=Compare-Object $inputs $compiled | Select-Object -First 1
    if ($difference) { throw "Build inputs changed in $Source ($($difference.InputObject)). Rebuild before packaging." }
    foreach ($file in $inputs) { Assert-EqualFile "$Source/$file" "$Snapshot/$file" }
    Write-Output "Verified $($inputs.Count) inputs in $(Split-Path -Leaf $Source)."
}
Assert-GameInputs "$project/Assets" "$Stage/Assets" @('Editor.meta','Editor\WindowsBuild.cs',
    'Editor\WindowsBuild.cs.meta','PlayerCheck.cs','PlayerCheck.cs.meta')
Assert-GameInputs "$project/Packages" "$Stage/Packages"
Assert-GameInputs "$project/ProjectSettings" "$Stage/SourceSettings"
if (!$PlayerOnly) {
    foreach ($file in 'Launcher.cs','Art.cs') { Assert-EqualFile "$PSScriptRoot/$file" "$Stage/$file" }
    foreach ($render in 'Cover.png','Leaf.png') { Assert-EqualFile "$project/ArtSource/$render" "$Stage/$render" }
    Assert-EqualFile "$project/Assets/View/DisplayBrightness.cs" "$Stage/DisplayBrightness.cs"
}
Assert-EqualFile "$PSScriptRoot/PlayerCheck.cs" "$Stage/Assets/PlayerCheck.cs"
Assert-EqualFile "$PSScriptRoot/WindowsBuild.cs" "$Stage/Assets/Editor/WindowsBuild.cs"
$files=@(Get-RelativeFiles "$Stage/Output/Game")
if ($PlayerOnly) {
    if ($files -notcontains 'LawnFragments.exe' -or $files -like '*Launcher*.exe' -or $files -like '*启动器*.exe') {
        throw 'Unexpected standalone game files.'
    }
} else {
    Assert-EqualFile "$Stage/Launcher.exe" "$builds/Windows/$launcher"
    if (Compare-Object $files (Get-RelativeFiles "$builds/Windows/Game")) { throw 'Unexpected player files.' }
    foreach ($file in $files) { Assert-EqualFile "$Stage/Output/Game/$file" "$builds/Windows/Game/$file" }
}

# No logs, templates, test data or previous builds in either package.
$run=[guid]::NewGuid().ToString('N').Substring(0,8)
$work=Join-Path $builds "PackageQA-$run"
[void][IO.Directory]::CreateDirectory("$work/Bundle")
Write-Output $work
if (!$PlayerOnly) { Copy-Item -LiteralPath "$Stage/Launcher.exe" -Destination "$work/Bundle/$launcher" }
Copy-Item -LiteralPath "$Stage/Output/Game" -Destination "$work/Bundle" -Recurse
$zip=Join-Path $work 'Candidate.zip'
[IO.Compression.ZipFile]::CreateFromDirectory("$work/Bundle",$zip,[IO.Compression.CompressionLevel]::Optimal,$false)
$install=Join-Path $work '草坪碎片 3D'
[IO.Compression.ZipFile]::ExtractToDirectory($zip,$install)
if (!$PlayerOnly) { Assert-EqualFile "$Stage/Launcher.exe" "$install/$launcher" }
if (Compare-Object $files (Get-RelativeFiles "$install/Game")) { throw 'Unexpected files in the extracted game.' }
foreach ($file in $files) { Assert-EqualFile "$Stage/Output/Game/$file" "$install/Game/$file" }
Write-Output "Extracted $($files.Count) matching player files."
$brightness=$null
$entries=if ($PlayerOnly) { 'player' } else { '--preview','--check','--check-enter','--play --check' }
foreach ($entry in $entries) {
    $dir=Join-Path $work ($entry.Replace(' ','-').TrimStart('-'))
    [void][IO.Directory]::CreateDirectory($dir)
    if ($PlayerOnly) {
        foreach ($other in Get-Process -Name LawnFragments -ErrorAction SilentlyContinue) {
            if (!$other.HasExited -and !$other.WaitForExit(300000)) { throw 'Another game is still active.' }
        }
        $argsForPlayer='-gglf-check -logFile "{0}/Verify.log"' -f $dir
        $job=Start-Process -WindowStyle Hidden -FilePath "$install/Game/LawnFragments.exe" -WorkingDirectory "$install/Game" -ArgumentList $argsForPlayer -PassThru
    } else {
        $job=Start-Process -WindowStyle Hidden -FilePath "$install/$launcher" -WorkingDirectory $dir -ArgumentList $entry -PassThru
    }
    if (!$job.WaitForExit(60000) -or $job.ExitCode) { throw "Startup failed: $entry ($dir)" }
    if ($entry -eq '--preview') {
        if (!(Test-Path -LiteralPath "$dir/LauncherPreview.png")) { throw 'Launcher preview missing' }
        continue
    }
    $log=Get-Content -Raw -Encoding UTF8 -LiteralPath "$dir/Verify.log"
    if ($log -match 'Exception|Shader error|ReadPixels was' -or $log -notmatch 'Launcher check ready=True' -or
        $log -notmatch '(Launcher timing [^\r\n]+ brightness=(\d+) version=(\S+))') { throw "Invalid startup log: $dir" }
    if ($Matches[3] -ne $version) { throw "Unexpected application version $($Matches[3])" }
    if ($null -ne $brightness -and $brightness -ne $Matches[2]) { throw 'Brightness differs between launch modes.' }
    $brightness=$Matches[2]
    Write-Output "$entry $($Matches[1])"
}
$name=if ($PlayerOnly) {
    $id=(Split-Path $Stage -Leaf).Substring('LaunchBuild-'.Length)
    "草坪碎片-3D本体-v$version-Blender-$id-Windows-x64"
} else { "草坪碎片-3D本体-M0-M5-v$version-Windows-x64" }
$dest=Join-Path $builds "$name.zip"
if ((Test-Path -LiteralPath $dest) -and (!$PlayerOnly -or (Get-FileHash $dest).Hash -ne (Get-FileHash $zip).Hash)) {
    $dest=Join-Path $builds "$name-$run.zip"
}
if (!(Test-Path -LiteralPath $dest)) { Copy-Item -LiteralPath $zip -Destination $dest }
Assert-EqualFile $zip $dest
Get-FileHash -LiteralPath $dest | Format-List Hash,Path
