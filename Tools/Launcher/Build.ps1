[CmdletBinding()]
param(
    [string] $Unity,
    [switch] $LauncherOnly,
    [switch] $PlayerOnly,
    [switch] $PassThru
)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$destination = Join-Path $project 'Builds/Windows'
$stage = Join-Path $project ('Builds/LaunchBuild-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
$compiler = Join-Path $env:windir 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
if ($LauncherOnly -and $PlayerOnly) { throw 'Choose either the launcher or the standalone player.' }
if (!$PlayerOnly -and !(Test-Path -LiteralPath $compiler)) { throw "Missing .NET Framework compiler: $compiler" }
if (!$Unity) {
    $version = ((Get-Content "$project/ProjectSettings/ProjectVersion.txt" -First 1) -split ' ')[1]
    $Unity = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
}
if (!$LauncherOnly -and !(Test-Path -LiteralPath $Unity)) { throw "Unity not found: $Unity" }
if ($LauncherOnly -and !(Test-Path -LiteralPath "$destination/Game/LawnFragments.exe")) {
    throw 'Build the game before using -LauncherOnly.'
}
[void][IO.Directory]::CreateDirectory($stage)
if ((Get-Item -LiteralPath "$project/Builds").LinkType) { throw 'Unexpected linked Builds folder.' }
Push-Location -LiteralPath $stage
try {
    if (!$PlayerOnly) {
        foreach ($file in 'Launcher.cs','Art.cs') {
            Copy-Item -LiteralPath "$PSScriptRoot/$file" -Destination $stage
        }
        foreach ($render in 'Cover.png','Leaf.png') {
            Copy-Item -LiteralPath "$project/ArtSource/$render" -Destination $stage
        }
        Copy-Item -LiteralPath "$project/Assets/View/DisplayBrightness.cs" -Destination $stage
    }
    if (!$LauncherOnly) {
        foreach ($dir in 'Assets','Packages','ProjectSettings') {
            Copy-Item -LiteralPath "$project/$dir" -Destination $stage -Recurse
        }
        # Unity imports can rewrite player and graphics settings in the disposable
        # project. Keep the exact inputs for the packaging comparison.
        Copy-Item -LiteralPath "$stage/ProjectSettings" -Destination "$stage/SourceSettings" -Recurse
        [void][IO.Directory]::CreateDirectory("$stage/Assets/Editor")
        Copy-Item -LiteralPath "$PSScriptRoot\WindowsBuild.cs" -Destination "$stage/Assets/Editor"
        Copy-Item -LiteralPath "$PSScriptRoot\PlayerCheck.cs" -Destination "$stage/Assets"
        $arguments = '-batchmode -quit -projectPath "{0}" -executeMethod WindowsBuild.Build -logFile "{0}/Build.log"' -f $stage
        $job = Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
        if ($job.ExitCode -ne 0 -or !(Test-Path "$stage/Output/Game/LawnFragments.exe")) {
            throw "Build failed. See $stage/Build.log"
        }
    }
    if ($PlayerOnly) {
        # Produce an independent Unity build without altering the existing Windows distribution.
        $player="$stage/Output/Game/LawnFragments.exe"
        if ($PassThru) { [pscustomobject]@{Stage=$stage; Player=$player} }
        else { Write-Output $player }
        return
    }
    & $compiler /nologo /target:exe /codepage:65001 /r:System.Drawing.dll Art.cs
    if ($LASTEXITCODE) { throw 'Art compilation failed.' }
    & "$stage/Art.exe"
    if ($LASTEXITCODE) { throw 'Art generation failed.' }
    & $compiler /nologo /target:winexe /codepage:65001 /optimize+ /r:System.Drawing.dll /r:System.Windows.Forms.dll /win32icon:Leaf.ico /resource:Cover.png /out:Launcher.exe Launcher.cs DisplayBrightness.cs
    if ($LASTEXITCODE) { throw 'Launcher compilation failed.' }

    [void][IO.Directory]::CreateDirectory($destination)
    if ((Get-Item -LiteralPath $destination).LinkType) { throw 'Unexpected linked Windows folder.' }
    $name = '草坪碎片启动器.exe'
    if (Test-Path -LiteralPath "$destination/$name") {
        if ((Get-Item -LiteralPath "$destination/$name").LinkType) { throw 'Unexpected linked launcher.' }
        Copy-Item -LiteralPath "$destination/$name" -Destination "$stage/PreviousLauncher.exe"
    }
    if (!$LauncherOnly) {
        if (Test-Path -LiteralPath "$destination/Game") {
            # Keep the previous player separate so obsolete files cannot enter the new bundle.
            $old = (Resolve-Path -LiteralPath "$destination/Game").Path
            if ($old -ne [IO.Path]::GetFullPath("$destination/Game") -or (Get-Item -LiteralPath $old).LinkType) {
                throw "Unexpected output folder: $old"
            }
            Move-Item -LiteralPath $old -Destination "$stage/PreviousGame"
        }
        try { Copy-Item -LiteralPath "$stage/Output/Game" -Destination $destination -Recurse }
        catch {
            if (Test-Path -LiteralPath "$stage/PreviousGame") { Write-Warning "Previous build retained in $stage/PreviousGame" }
            throw
        }
    }
    Copy-Item -LiteralPath "$stage/Launcher.exe" -Destination "$destination/$name" -Force
    if ($PassThru) { [pscustomobject]@{Stage=$stage; Launcher="$destination/$name"} }
    else { Write-Output "$destination/$name" }
}
finally { Pop-Location }
