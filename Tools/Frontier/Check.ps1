[CmdletBinding()]
param([string]$Unity,[ValidateRange(1,125)][int]$Seeds=10,[ValidateRange(0,100)][int]$Survey=0,[switch]$Tactics,[switch]$FirstField,[switch]$Distinct,[switch]$SecondField,[switch]$EndlessSweep,[switch]$ThirdField)
$ErrorActionPreference = 'Stop'
if (([int]$FirstField.IsPresent+[int]$SecondField.IsPresent+[int]$ThirdField.IsPresent) -gt 1) { throw 'Choose one replay version.' }
if (([int]$Tactics.IsPresent+[int]$Distinct.IsPresent+[int]$EndlessSweep.IsPresent+[int]($Survey -gt 0)) -gt 1) {
    throw 'Choose one of -Tactics, -Distinct, -Survey, or -EndlessSweep.'
}
$project = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$version = ((Get-Content "$project/ProjectSettings/ProjectVersion.txt" -First 1) -split ' ')[1]
if (!$Unity) { $Unity = "$env:ProgramFiles/Unity/Hub/Editor/$version/Editor/Unity.exe" }
$mono = Join-Path (Split-Path -Parent $Unity) 'Data/MonoBleedingEdge'
if (!(Test-Path -LiteralPath "$mono/bin/mono.exe")) { throw "Unity Mono not found at $mono" }
$stage = Join-Path $project ('Builds/FrontierRun-' + [guid]::NewGuid().ToString('N').Substring(0,8))
[void][IO.Directory]::CreateDirectory($stage)
Write-Output $stage
$files = (Get-ChildItem -LiteralPath "$project/Assets/Sim" -Recurse -Filter '*.cs').FullName
$defines=if ($FirstField) { '/define:GG_FIRST_FIELD' } elseif ($SecondField) { '/define:GG_SECOND_FIELD' } elseif ($ThirdField) { '/define:GG_THIRD_FIELD' } else { '/define:GG_CURRENT_FIELD' }
& "$mono/bin/mono.exe" "$mono/lib/mono/4.5/csc.exe" /nologo /main:Progression /optimize+ $defines "/out:$stage/Progression.exe" $files "$PSScriptRoot/Progression.cs" "$PSScriptRoot/PairedSurvey.cs" "$PSScriptRoot/../Headless/Program.cs" "$PSScriptRoot/../Parity/SampleRules.cs"
if ($LASTEXITCODE) { throw 'Frontier probe compilation failed' }
$suite=if ($EndlessSweep) {3} elseif ($Distinct) {2} elseif ($Tactics) {1} else {0}
& "$mono/bin/mono.exe" "$stage/Progression.exe" "$stage" $Seeds $Survey $suite
if ($LASTEXITCODE) { throw "Frontier probe failed. Inspect $stage" }
