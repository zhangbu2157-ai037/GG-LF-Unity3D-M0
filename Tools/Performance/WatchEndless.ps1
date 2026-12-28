# Unity's Mono player can report a zero working set. Read only the test player
# from the parent PowerShell process and keep these samples separate from Unity memory.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][Diagnostics.Process]$Player,
    [Parameter(Mandatory)][string]$Stage,
    [Parameter(Mandatory)][ValidateRange(1,20)][int]$Rounds
)
$ErrorActionPreference='Stop'
$expected=(Resolve-Path -LiteralPath "$Stage/Output/Game/LawnFragments.exe").Path
if ($Player.Path -ne $expected -or (Split-Path -Leaf $Stage) -notmatch '^Perf-[a-f0-9]{8}$') {
    throw 'Expected the isolated benchmark player'
}
$target=Join-Path $Stage 'Process.csv'
$out=[IO.StreamWriter]::new([IO.File]::Open($target,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::Read))
try {
    $start=$Player.StartTime.ToUniversalTime()
    $out.WriteLine('playerMs,workingSet,privateBytes')
    do {
        $Player.Refresh()
        if ($Player.HasExited) { break }
        $ms=[long]([DateTime]::UtcNow-$start).TotalMilliseconds
        if ($ms -gt 1800000*$Rounds) { throw "Endless player timed out. See $Stage/Verify.log" }
        try {
            $working=$Player.WorkingSet64
            $bytes=$Player.PrivateMemorySize64
        } catch {
            if ($Player.HasExited) { break }
            throw
        }
        if ($working -gt 0 -and $bytes -gt 0) {
            $out.WriteLine("$ms,$working,$bytes")
            $out.Flush()
        }
    } until ($Player.WaitForExit(5000))
} finally { $out.Dispose() }
