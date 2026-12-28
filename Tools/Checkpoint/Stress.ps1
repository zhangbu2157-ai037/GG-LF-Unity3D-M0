[CmdletBinding()]
param([string]$Unity,[switch]$All)

$ErrorActionPreference = 'Stop'
$project = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$version = ((Get-Content "$project/ProjectSettings/ProjectVersion.txt" -First 1) -split ' ')[1]
if (!$Unity) { $Unity = "$env:ProgramFiles/Unity/Hub/Editor/$version/Editor/Unity.exe" }
$mono = Join-Path (Split-Path -Parent $Unity) 'Data/MonoBleedingEdge'
if (!(Test-Path -LiteralPath "$mono/bin/mono.exe")) { throw "Unity Mono not found at $mono" }
$stage = Join-Path $project ('Builds/CheckpointRun-' + [guid]::NewGuid().ToString('N').Substring(0,8))
[void][IO.Directory]::CreateDirectory($stage)
Write-Output $stage
$files = (Get-ChildItem -LiteralPath "$project/Assets/Sim" -Recurse -Filter '*.cs').FullName
& "$mono/bin/mono.exe" "$mono/lib/mono/4.5/csc.exe" /nologo /optimize+ "/out:$stage/Batch.exe" $files "$PSScriptRoot/Stress.cs"
if ($LASTEXITCODE) { throw 'Headless compilation failed' }
& "$mono/bin/mono.exe" "$stage/Batch.exe" ([int]$All.IsPresent) | Tee-Object -FilePath "$stage/Stress.log"
if ($LASTEXITCODE) { throw 'Checkpoint stress failed' }
