[CmdletBinding()]
param([string]$Unity, [switch]$Check)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$version = ((Get-Content "$project/ProjectSettings/ProjectVersion.txt" -First 1) -split ' ')[1]
if (!$Unity) { $Unity = "$env:ProgramFiles/Unity/Hub/Editor/$version/Editor/Unity.exe" }
$mono = Join-Path (Split-Path -Parent $Unity) 'Data/MonoBleedingEdge'
if (!(Test-Path -LiteralPath "$mono/bin/mono.exe")) { throw "Unity Mono not found at $mono" }
$stage = Join-Path $project ('Builds/FieldGuide-' + [guid]::NewGuid().ToString('N').Substring(0,8))
[void][IO.Directory]::CreateDirectory($stage)
$files = (Get-ChildItem -LiteralPath "$project/Assets/Sim" -Recurse -Filter '*.cs').FullName
& "$mono/bin/mono.exe" "$mono/lib/mono/4.5/csc.exe" /nologo /optimize+ "/out:$stage/Guide.exe" $files "$PSScriptRoot/Guide.cs"
if ($LASTEXITCODE) { throw 'Guide compilation failed' }
$mode = if ($Check) { 'check' } else { 'write' }
& "$mono/bin/mono.exe" "$stage/Guide.exe" "$project/docs/FIELD-GUIDE.md" $mode
if ($LASTEXITCODE) { throw 'Run Tools/Parity/Guide.ps1 to update the field guide and review changes.' }
