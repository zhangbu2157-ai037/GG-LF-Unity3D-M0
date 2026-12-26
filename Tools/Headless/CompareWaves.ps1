[CmdletBinding()]
param([string]$Unity)

$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$version = ((Get-Content "$project/ProjectSettings/ProjectVersion.txt" -First 1) -split ' ')[1]
if (!$Unity) { $Unity = "$env:ProgramFiles/Unity/Hub/Editor/$version/Editor/Unity.exe" }
$mono = Join-Path (Split-Path -Parent $Unity) 'Data/MonoBleedingEdge'
if (!(Test-Path -LiteralPath "$mono/bin/mono.exe")) { throw "Unity Mono not found at $mono" }
$stage = Join-Path $project ('Builds/WaveRun-' + [guid]::NewGuid().ToString('N').Substring(0,8))
[void][IO.Directory]::CreateDirectory($stage)
Write-Output $stage
$files = (Get-ChildItem -LiteralPath "$project/Assets/Sim" -Recurse -Filter '*.cs').FullName
& "$mono/bin/mono.exe" "$mono/lib/mono/4.5/csc.exe" /nologo /optimize+ "/out:$stage/Batch.exe" $files "$PSScriptRoot/Program.cs"
if ($LASTEXITCODE) { throw 'Headless compilation failed' }
& "$mono/bin/mono.exe" "$stage/Batch.exe" --compare > "$stage/Batch.log"
if ($LASTEXITCODE) { throw "Comparison failed. Check $stage/Batch.log" }
$lines = Get-Content "$stage/Batch.log"
if ($lines -notcontains 'PASS canonical smoke') { throw 'Incomplete run' }
$engine = (Get-Item -LiteralPath $Unity).VersionInfo.ProductVersion
@("unity=$engine", "project=$version", ($lines -match '^META,')) | Set-Content "$stage/Run.txt"
foreach ($kind in 'REPORT','LEAK') {
    $lines | Where-Object { $_.StartsWith("$kind,") } | ForEach-Object { $_.Substring($kind.Length+1) } |
        Set-Content "$stage/$kind.csv" -Encoding utf8
}
$reports = Import-Csv "$stage/REPORT.csv"
$results = foreach ($group in ($reports | Group-Object strategy,faction,seed)) {
    $last = $group.Group[-1]
    $outcome = if ($last.result -eq 'clear') { 'won' } else { 'lost' }
    [pscustomobject]@{strategy=$last.strategy; faction=$last.faction; seed=$last.seed; result=$outcome;
        finalWave=$last.wave; core=$last.endCore; energy=$last.energy}
}
if ($results.Count -ne 60) { throw 'Expected 60 matches' }
$results | Export-Csv "$stage/Matches.csv" -NoTypeInformation -Encoding utf8
$results | Group-Object strategy,faction,result | Select-Object Name,Count
