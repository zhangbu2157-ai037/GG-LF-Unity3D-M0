[CmdletBinding()]
param(
    [string] $Unity,
    [switch] $LauncherOnly
)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$destination = Join-Path $project 'Builds/Windows'
$stage = Join-Path $project ('Builds/LaunchBuild-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
$compiler = Join-Path $env:windir 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw "Missing .NET Framework compiler: $compiler" }
if (!$Unity) {
    $version = ((Get-Content "$project/ProjectSettings/ProjectVersion.txt" -First 1) -split ' ')[1]
    $Unity = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
}
if (!$LauncherOnly -and !(Test-Path -LiteralPath $Unity)) { throw "Unity not found: $Unity" }
if ($LauncherOnly -and !(Test-Path -LiteralPath "$destination/Game/LawnFragments.exe")) {
    throw 'Build the game before using -LauncherOnly.'
}
[void][IO.Directory]::CreateDirectory($stage)
Push-Location -LiteralPath $stage
try {
    if (!$LauncherOnly) {
        foreach ($dir in 'Assets','Packages','ProjectSettings') {
            Copy-Item -LiteralPath "$project/$dir" -Destination $stage -Recurse
        }
        [void][IO.Directory]::CreateDirectory("$stage/Assets/Editor")
        Copy-Item -LiteralPath "$PSScriptRoot\WindowsBuild.cs" -Destination "$stage/Assets/Editor"
        Copy-Item -LiteralPath "$PSScriptRoot\PlayerCheck.cs" -Destination "$stage/Assets"
        $arguments = '-batchmode -quit -projectPath "{0}" -executeMethod WindowsBuild.Build -logFile "{0}/Build.log"' -f $stage
        $job = Start-Process -FilePath $Unity -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait
        if ($job.ExitCode -ne 0 -or !(Test-Path "$stage/Output/Game/LawnFragments.exe")) {
            throw "Build failed. See $stage/Build.log"
        }
    }
    & $compiler /nologo /target:exe /codepage:65001 /r:System.Drawing.dll "$PSScriptRoot\Art.cs"
    if ($LASTEXITCODE) { throw 'Art compilation failed.' }
    & "$stage/Art.exe"
    if ($LASTEXITCODE) { throw 'Art generation failed.' }
    & $compiler /nologo /target:winexe /codepage:65001 /optimize+ /r:System.Drawing.dll /r:System.Windows.Forms.dll /win32icon:Leaf.ico /resource:Cover.png /out:Launcher.exe "$PSScriptRoot\Launcher.cs" "$project\Assets\View\DisplayBrightness.cs"
    if ($LASTEXITCODE) { throw 'Launcher compilation failed.' }

    [void][IO.Directory]::CreateDirectory($destination)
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
    $name = '草坪碎片启动器.exe'
    Copy-Item -LiteralPath "$stage/Launcher.exe" -Destination "$destination/$name" -Force
    Write-Output "$destination/$name"
}
finally { Pop-Location }
