param([string]$Path)

if (-not $Path) {
    $folder = Join-Path $env:LOCALAPPDATA "KlangHub\logs"
    $newest = Get-ChildItem $folder -Filter klanghub-*.log -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $newest) { Write-Output "No log yet in $folder"; exit 1 }
    $Path = $newest.FullName
}

if (-not (Test-Path $Path)) { Write-Output "Not found: $Path"; exit 1 }

$stream = [System.IO.File]::Open($Path, 'Open', 'Read', 'ReadWrite')
$reader = New-Object System.IO.StreamReader($stream)
$lines = $reader.ReadToEnd() -split "`r?`n" | Where-Object { $_ }
$reader.Dispose(); $stream.Dispose()

Write-Output "Log:    $Path"
Write-Output "Lines:  $($lines.Count)"
$lines | Where-Object { $_.StartsWith('---') } | ForEach-Object { Write-Output $_ }

$rooms = [ordered]@{}
$captureLost = 0
$problems = @()

foreach ($line in $lines) {
    if ($line -notmatch '^(?<at>\d{2}:\d{2}:\d{2})\.\d{3} (?<mark>ERR|WRN|   ) ?(?<text>.*)$') { continue }
    $at = $Matches.at; $mark = $Matches.mark; $text = $Matches.text

    if ($text.StartsWith('Capture lost')) { $captureLost++ }
    if ($mark -ne '   ') { $problems += "$at $mark $text" }
    if ($text -notmatch '^\s*(?:(?:in|out|ex|sync:)\s+)?\[(?<room>[^\]]+)\]') { continue }

    $name = $Matches.room
    if (-not $rooms.Contains($name)) {
        $rooms[$name] = [pscustomobject]@{ Room = $name; Launches = 0; Streams = 0; Reloads = 0; Drops = 0; Corrections = 0; LargestMs = 0; Errors = 0 }
    }

    $room = $rooms[$name]
    if ($text -match '\] launching ') { $room.Launches++ }
    if ($text -match '\] stream starts ') { $room.Streams++ }
    if ($text -match 'loading the stream again') { $room.Reloads++ }
    if ($text -match 'Connection closed') { $room.Drops++ }
    if ($mark -eq 'ERR') { $room.Errors++ }
    if ($text -match '(?:moved|nudged) by (?<ms>[+-]?\d+) ms') {
        $room.Corrections++
        $room.LargestMs = [math]::Max($room.LargestMs, [math]::Abs([int]$Matches.ms))
    }
}

Write-Output "Capture lost: $captureLost"
$rooms.Values | Format-Table -AutoSize | Out-String | Write-Output
Write-Output "Problems: $($problems.Count)"
$problems | Select-Object -Last 20 | ForEach-Object { Write-Output "  $_" }
