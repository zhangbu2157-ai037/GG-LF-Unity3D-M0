[CmdletBinding()]
param([string]$Unity, [ValidateRange(-1,63)][int]$Mask=-1,[switch]$FirstField,[switch]$SecondField,[switch]$ThirdField)
$ErrorActionPreference = 'Stop'
if (([int]$FirstField.IsPresent+[int]$SecondField.IsPresent+[int]$ThirdField.IsPresent) -gt 1) { throw 'Choose one replay version.' }
$project = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$version = ((Get-Content "$project/ProjectSettings/ProjectVersion.txt" -First 1) -split ' ')[1]
if (!$Unity) { $Unity = "$env:ProgramFiles/Unity/Hub/Editor/$version/Editor/Unity.exe" }
$mono = Join-Path (Split-Path -Parent $Unity) 'Data/MonoBleedingEdge'
if (!(Test-Path -LiteralPath "$mono/bin/mono.exe")) { throw "Unity Mono not found at $mono" }
$stage = Join-Path $project ('Builds/LayerCheck-' + [guid]::NewGuid().ToString('N').Substring(0,8))
[void][IO.Directory]::CreateDirectory($stage)
$files = (Get-ChildItem -LiteralPath "$project/Assets/Sim" -Recurse -Filter '*.cs').FullName
Write-Output $stage
$defines='/define:GG_LAYER_TESTS'
if ($FirstField) { $defines+=',GG_FIRST_FIELD' }
if ($SecondField) { $defines+=',GG_SECOND_FIELD' }
if ($ThirdField) { $defines+=',GG_THIRD_FIELD' }
& "$mono/bin/mono.exe" "$mono/lib/mono/4.5/csc.exe" /nologo /optimize+ $defines "/out:$stage/Layers.exe" $files "$PSScriptRoot/Layers.cs" "$PSScriptRoot/SampleRules.cs"
if ($LASTEXITCODE) { throw 'Layer probe compilation failed' }
& "$mono/bin/mono.exe" "$stage/Layers.exe" "$stage/Layers.csv" $Mask
if ($LASTEXITCODE) { throw "Layer comparison failed at $stage" }
