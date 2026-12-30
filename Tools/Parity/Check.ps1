[CmdletBinding()]
param([string]$Unity,[switch]$Web,[switch]$Full,[switch]$PlayMode,[switch]$FirstField,[switch]$SecondField,[switch]$ThirdField,[switch]$EndlessSweep)
$ErrorActionPreference='Stop'
$project=(Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$version=((Get-Content -LiteralPath "$project/ProjectSettings/ProjectVersion.txt" -First 1) -split ' ')[1]
if (!$Unity) { $Unity="$env:ProgramFiles/Unity/Hub/Editor/$version/Editor/Unity.exe" }

function Invoke-GameValidation([string]$Module,[string[]]$Values=@()) {
    & node $Module @Values
    if ($LASTEXITCODE) { throw "Failed $Module $Values" }
}

# Each headless suite compiles its own copy. Never combine results from different
# source revisions into one full pass if the project is being edited concurrently.
function Get-ValidationInputs {
    $inputs=@('Assets','ArtSource','Packages','ProjectSettings','Tools/Art','Tools/Checkpoint','Tools/Data',
        'Tools/Frontier','Tools/Headless','Tools/Parity','Tools/Space')
    Get-ChildItem -LiteralPath $inputs -Recurse -File | Get-FileHash -Algorithm SHA256
}
function Confirm-ValidationInputs {
    if (!$Full) { return }
    $diff=Compare-Object -ReferenceObject $initialInputs -DifferenceObject @(Get-ValidationInputs) -Property Path,Hash
    if ($diff) {
        $paths=($diff.Path | Sort-Object -Unique | Select-Object -First 8) -join ', '
        throw "Inputs changed during -Full. Rerun with one revision. Changed files include $paths"
    }
}
function Confirm-PlayModeCoverage([System.Xml.XmlElement]$Suite) {
    # Unity can report success when it discovers only a subset of the fixtures.
    $listed=@{}
    foreach ($line in Get-Content -LiteralPath "$project/docs/CONSISTENCY.md" -Encoding UTF8) {
        if ($line -cmatch '^\| \[(\w+Tests)\]\(\.\./Assets/Tests/\1\.cs\) \| (\d+) \|') {
            $listed.Add($Matches[1],[int]$Matches[2])
        }
    }
    $sources=@(Get-ChildItem -LiteralPath "$project/Assets/Tests" -Recurse -File -Filter '*Tests.cs')
    if (!$listed.Count -or (Compare-Object $sources.BaseName @($listed.Keys) -CaseSensitive)) {
        throw 'Review the test suite links in docs/CONSISTENCY.md against Assets/Tests.'
    }
    $executed=0
    foreach ($fixture in $Suite.SelectNodes(".//test-suite[@type='TestFixture']")) {
        $name=$fixture.GetAttribute('name')
        $passed=$fixture.SelectNodes(".//test-case[@result='Passed']").Count
        if (!$passed -or $passed -ne $listed[$name]) {
            throw "Play Mode $name ran $passed cases. Review the documented count ($($listed[$name])) and test discovery."
        }
        $executed+=$passed
        $listed.Remove($name)
    }
    if ($listed.Count -or $executed -ne [int]$Suite.GetAttribute('total')) {
        throw "Incomplete Play Mode coverage. Ran $executed tests. Missing $($listed.Keys -join ', ')."
    }
    Write-Output "Verified $($sources.Count) documented test groups."
}
function Invoke-RecordedSuite([string]$Name,[string]$Script,[hashtable]$Options=@{}) {
    Confirm-ValidationInputs
    Write-Host "Running $Name"
    $dir=$null
    & $Script -Unity $Unity @Options | ForEach-Object {
        if (!$dir -and $_ -is [string] -and (Test-Path -LiteralPath $_ -PathType Container)) {
            $dir=$_
            Write-Host $dir
        } elseif ($_ -is [string]) { Write-Host $_ }
    }
    if (!$dir) { throw "Missing output directory from $Script" }
    Invoke-GameValidation 'Tools/Parity/Check.mjs' @($Name,$dir) | Out-Host
    return $dir
}

Push-Location -LiteralPath $project
try {
    if ($Full) { $initialInputs=@(Get-ValidationInputs) }
    Invoke-GameValidation 'Tools/Parity/Check.mjs'
    & ./Tools/Art/DeckAtlas.ps1 -Check
    & ./Tools/Parity/Guide.ps1 -Unity $Unity -Check
    if ($Web) {
        Invoke-GameValidation 'Tools/Data/CompareData.mjs'
        Invoke-GameValidation 'Tools/Data/WebFixture.mjs'
    }
    if ($PlayMode) {
        $stage=Join-Path $project ('Builds/CoreTest-'+[guid]::NewGuid().ToString('N').Substring(0,8))
        [void][IO.Directory]::CreateDirectory($stage)
        Write-Output $stage
        foreach ($item in 'Assets','ProjectSettings','Packages') {
            Copy-Item -LiteralPath $item -Destination $stage -Recurse
        }
        $flags='-batchmode -projectPath "{0}" -runTests -testPlatform PlayMode -testResults "{0}/Test.xml" -logFile "{0}/Test.log"' -f $stage
        $job=Start-Process -WindowStyle Hidden -PassThru -FilePath $Unity -ArgumentList $flags
        $job.WaitForExit()
        if (!(Test-Path -LiteralPath "$stage/Test.xml")) { throw "No Play Mode results (exit $($job.ExitCode)). Inspect $stage/Test.log" }
        $suite=([xml](Get-Content -Raw -Encoding UTF8 -LiteralPath "$stage/Test.xml")).'test-run'
        $problems=@($suite.SelectNodes(".//test-case[@result!='Passed']"))
        if ($job.ExitCode -or $suite.result -ne 'Passed' -or [int]$suite.passed -le 0 -or
            $suite.total -ne $suite.passed -or $problems.Count) {
            foreach ($case in ($problems | Select-Object -First 10)) {
                $details=$case.SelectSingleNode('./failure/message|./reason/message')
                Write-Warning "$($case.result) $($case.fullname) $($details.InnerText)"
            }
            throw "Play Mode $($suite.passed)/$($suite.total), exit $($job.ExitCode). Inspect $stage/Test.xml and Test.log"
        }
        Confirm-PlayModeCoverage $suite
        Write-Output "Play Mode $($suite.passed)/$($suite.total)"
    }
    if ($Full -or $FirstField) {
        [void](Invoke-RecordedSuite 'first-layers' './Tools/Parity/Layers.ps1' @{FirstField=$true})
        [void](Invoke-RecordedSuite 'first-tactics' './Tools/Frontier/Check.ps1' @{Seeds=10;Tactics=$true;FirstField=$true})
        [void](Invoke-RecordedSuite 'first-frontier' './Tools/Frontier/Check.ps1' @{Seeds=10;Survey=10;FirstField=$true})
    }
    if ($Full -or $SecondField) {
        [void](Invoke-RecordedSuite 'second-layers' './Tools/Parity/Layers.ps1' @{SecondField=$true})
        [void](Invoke-RecordedSuite 'second-distinct' './Tools/Frontier/Check.ps1' @{Seeds=10;Distinct=$true;SecondField=$true})
        [void](Invoke-RecordedSuite 'second-tactics' './Tools/Frontier/Check.ps1' @{Seeds=10;Tactics=$true;SecondField=$true})
        [void](Invoke-RecordedSuite 'second-frontier' './Tools/Frontier/Check.ps1' @{Seeds=10;Survey=10;SecondField=$true})
    }
    if ($Full -or $ThirdField) {
        [void](Invoke-RecordedSuite 'third-layers' './Tools/Parity/Layers.ps1' @{ThirdField=$true})
        [void](Invoke-RecordedSuite 'third-distinct' './Tools/Frontier/Check.ps1' @{Seeds=10;Distinct=$true;ThirdField=$true})
        [void](Invoke-RecordedSuite 'third-tactics' './Tools/Frontier/Check.ps1' @{Seeds=10;Tactics=$true;ThirdField=$true})
        [void](Invoke-RecordedSuite 'third-frontier' './Tools/Frontier/Check.ps1' @{Seeds=10;Survey=10;ThirdField=$true})
        [void](Invoke-RecordedSuite 'third-endless' './Tools/Frontier/Check.ps1' @{Seeds=125;EndlessSweep=$true;ThirdField=$true})
    }
    if ($Full) {
        [void](Invoke-RecordedSuite 'legacy' './Tools/Headless/CompareWaves.ps1')
        [void](Invoke-RecordedSuite 'space' './Tools/Space/Check.ps1')
        [void](Invoke-RecordedSuite 'layers' './Tools/Parity/Layers.ps1')
        [void](Invoke-RecordedSuite 'distinct' './Tools/Frontier/Check.ps1' @{Seeds=10;Distinct=$true})
        [void](Invoke-RecordedSuite 'checkpoints' './Tools/Checkpoint/Stress.ps1' @{All=$true})
        $tactics=Invoke-RecordedSuite 'tactics' './Tools/Frontier/Check.ps1' @{Seeds=10;Tactics=$true}
        $campaign=Invoke-RecordedSuite 'frontier' './Tools/Frontier/Check.ps1' @{Seeds=10;Survey=10}
        Invoke-GameValidation 'Tools/Frontier/Summarize.mjs' @($campaign,$tactics,'--check')
    }
    if ($Full -or $EndlessSweep) {
        [void](Invoke-RecordedSuite 'endless' './Tools/Frontier/Check.ps1' @{Seeds=125;EndlessSweep=$true})
    }
    if ($Full) {
        Confirm-ValidationInputs
        Write-Output "Verified $($initialInputs.Count) unchanged source, data and project inputs."
        Invoke-GameValidation 'Tools/Parity/Check.mjs'
    }
    Write-Output 'All selected checks passed.'
} finally { Pop-Location }
