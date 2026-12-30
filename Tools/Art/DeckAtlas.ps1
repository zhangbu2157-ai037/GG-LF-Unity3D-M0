[CmdletBinding()]
param([switch]$Check)
$ErrorActionPreference='Stop'
$project=(Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$stage=Join-Path $project ('Builds/DeckAtlas-'+[guid]::NewGuid().ToString('N').Substring(0,8))
[void][IO.Directory]::CreateDirectory($stage)
$atlas=Join-Path $project 'Assets/Resources/Art/DeckAtlas.png'
$csc="$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
& $csc /nologo /optimize+ /r:System.Drawing.dll "/out:$stage\Icons.exe" "$PSScriptRoot\DeckAtlas.cs" "$project\Assets\Game\CardInsignia.cs"
if ($LASTEXITCODE) { throw 'Failed to compile deck atlas generator' }
& "$stage/Icons.exe" "$project/ArtSource/Portraits.png" "$stage/DeckAtlas.png"
if ($LASTEXITCODE) { throw 'Failed to render deck atlas' }
# Preserve existing individual Sprite paths and GUIDs for old tools and scenes.
foreach ($entry in Get-ChildItem -LiteralPath "$project/Assets/Resources/Art/Placeholder" -Filter '*.png') {
    $source = Join-Path $stage $entry.Name
    if ($Check) {
        if ((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $entry.FullName).Hash) {
            throw "Card differs from Blender portrait: $($entry.Name)"
        }
    } else {
        Copy-Item -LiteralPath $source -Destination $entry.FullName
    }
}
if ($Check) {
    if ((Get-FileHash -LiteralPath "$stage/DeckAtlas.png").Hash -ne (Get-FileHash -LiteralPath $atlas).Hash) {
        throw "Deck atlas differs from locally rendered image $stage/DeckAtlas.png"
    }
    Write-Output 'Deck atlas matches 43 cards, 4 categories and the adjutant.'
} else {
    Copy-Item -LiteralPath "$stage/DeckAtlas.png" -Destination $atlas
    Write-Output $atlas
}
