

param(
    [switch]$Staged,
    [switch]$History,
    [switch]$AllowMissingWordList,
    [string]$WordListPath
)

if (-not $WordListPath) {
    if ($env:KLANGHUB_PRIVATE_WORDS) {
        $WordListPath = $env:KLANGHUB_PRIVATE_WORDS
    }
    else {
        $preferred = Join-Path $env:APPDATA      "KlangHub-private\private-words.txt"
        $legacy    = Join-Path $env:LOCALAPPDATA "KlangHub\private-words.txt"

        $WordListPath = if (Test-Path $preferred) { $preferred }
                        elseif (Test-Path $legacy) { $legacy }
                        else { $preferred }
    }
}

$ErrorActionPreference = 'Stop'
$findings = @()

$words = @()
if (Test-Path $WordListPath) {
    $words = Get-Content $WordListPath -Encoding UTF8 | ForEach-Object { $_.Trim() } |
             Where-Object { $_ -and -not $_.StartsWith('#') }
} elseif ($AllowMissingWordList) {
    Write-Output "note: no word list at $WordListPath - shape checks only, names are NOT checked."
} else {
    Write-Output ""
    Write-Output "REFUSED - there is no private word list at:"
    Write-Output "  $WordListPath"
    Write-Output ""
    Write-Output "That file holds the real names and identifiers this repository must never contain."
    Write-Output "It is deliberately kept outside the repository. Without it, only the SHAPE of private"
    Write-Output "data is checked, and no name would be caught - which is the one thing this is for."
    Write-Output ""
    Write-Output "Create it (one entry per line, '#' for comments), or pass -AllowMissingWordList to"
    Write-Output "run the shape checks alone and accept that names are unchecked."
    exit 1
}

if ($History) {
    $files = @()
} elseif ($Staged) {
    $files = git diff --cached --name-only --diff-filter=ACMR
} else {
    $files = git ls-files
}
$files = $files | Where-Object { $_ }

function Get-CheckedContent([string]$path) {
    if ($Staged) {
        $text = git show ":$path" 2>$null
    } elseif (Test-Path $path -PathType Leaf) {
        $text = Get-Content $path -Raw -Encoding UTF8 -ErrorAction SilentlyContinue
    } else {
        return $null
    }
    if ($text -is [array]) { $text = $text -join "`n" }
    return $text
}

$patterns = @(
    @{ Name = 'a mail address';
       Rx   = '(?<![A-Za-z0-9._%+-])[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}';
       Ok   = '(noreply|no-reply)|@(example\.(com|org|net|invalid)|users\.noreply\.github\.com)$|\.dll$' },
    @{ Name = 'a home directory (write %USERPROFILE% instead)';
       Rx   = '([A-Za-z]:[\\/]|/)(Users|home)[\\/](?!<|%|\{|\$)[A-Za-z0-9._-]+';
       Ok   = '(Users|home)[\\/](Public|All Users|Default|runner|root)\b' },
    @{ Name = 'a hardware address';
       Rx   = '(?<![0-9A-Fa-f:])([0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2}(?![0-9A-Fa-f:])';
       Ok   = '^(00:00:00:00:00:00|00:11:22:33:44:55|A4:B1:C2:D3:E4:F5|AA:BB:CC:DD:EE:FF|DE:AD:BE:EF:00:01)$' }
)

$forbiddenExtensions = @('.png', '.jpg', '.jpeg', '.gif', '.bmp', '.pdf', '.log', '.dmp', '.pcap',
                         '.pcapng', '.har', '.etl', '.zip', '.7z', '.rar', '.mp4', '.mov')

$shippedAssets = @(
    '^Source/KlangHub/KlangHub\.ico$',
    '^Source/KlangHub/Resources/artwork\.png$',
    '^Source/KlangHub/UserControls/[A-Za-z]+\.png$',
    '^installer/wizard-(small|large)(-\d+)?\.bmp$',
    '^docs/assets/app-shell\.png$',
    '^receiver/assets/[a-z]+\.png$'
)

$textExtensions = @('.cs', '.md', '.txt', '.html', '.css', '.js', '.json', '.xml', '.resx', '.csproj',
                    '.props', '.targets', '.ps1', '.psm1', '.psd1', '.iss', '.proto', '.config',
                    '.yml', '.yaml', '.gitignore', '.editorconfig', '.sln', '.xlf', '.sh', '.bat',
                    '.cmd', '.py', '.toml', '.ini', '.csv', '.svg')

$selfDescribing = 'check-no-private-data\.ps1$|RepositoryPrivacyTests\.cs$|^CLAUDE\.md$|^\.gitignore$'

function Test-OneFile([string]$path, [string]$content) {
    $local = @()

    $ext = [System.IO.Path]::GetExtension($path).ToLowerInvariant()
    $isAsset = $false
    foreach ($rx in $shippedAssets) { if ($path -match $rx) { $isAsset = $true; break } }

    if ($forbiddenExtensions -contains $ext -and -not $isAsset) {
        $local += "$path  - a screenshot, capture, archive or log; none of these belong in a public repository"
    }

    if ($null -eq $content) { return $local }
    if ($textExtensions -notcontains $ext -and $ext -ne '') { return $local }
    if ($path -match $selfDescribing) { return $local }

    foreach ($w in $words) {
        if ($content -match [regex]::Escape($w)) {
            $local += "$path  - contains an entry from the private word list"
            break
        }
    }

    foreach ($p in $patterns) {
        foreach ($hit in ([regex]$p.Rx).Matches($content)) {
            if ($hit.Value -notmatch $p.Ok) {
                $local += "$path  - contains $($p.Name)"
                break
            }
        }
    }

    return $local
}

$checked = 0
foreach ($f in $files) {
    $content = Get-CheckedContent $f
    $findings += Test-OneFile $f $content
    $checked++
}

if ($History) {
    Write-Output "Reading every blob reachable from a local branch or tag. This takes a while."

    $upstreamAuthors = @(
        'SamDel <github@deaut.nl>',
        'SamDel <25846417+SamDel@users.noreply.github.com>'
    )
    $allowedAuthors = '@users\.noreply\.github\.com>?$'
    $authors = git log --branches --tags --format='%an <%ae>%n%cn <%ce>' | Sort-Object -Unique
    foreach ($a in $authors) {
        if ($a -notmatch $allowedAuthors -and $upstreamAuthors -notcontains $a) {
            $findings += "commit metadata  - an author or committer is not a noreply address: $($a -replace '[A-Za-z0-9._%+-]+@','***@')"
        }
    }

    $objects = git rev-list --objects --branches --tags
    foreach ($line in $objects) {
        $sha, $path = $line -split ' ', 2
        if (-not $path) { continue }

        $type = git cat-file -t $sha 2>$null
        if ($type -ne 'blob') { continue }

        $ext = [System.IO.Path]::GetExtension($path).ToLowerInvariant()
        $content = $null
        if ($textExtensions -contains $ext -or $ext -eq '') {
            $content = git cat-file -p $sha 2>$null
            if ($content -is [array]) { $content = $content -join "`n" }
        }

        foreach ($finding in (Test-OneFile $path $content)) {
            $findings += "$finding  [in history, blob $($sha.Substring(0,8))]"
        }
        $checked++
    }

    foreach ($w in $words) {
        $touching = git log --branches --tags --format='%h' -S"$w" 2>$null
        if ($touching) {
            $findings += "history  - $(@($touching).Count) commit(s) add or remove an entry from the private word list: $($touching -join ', ')"
        }
        $inMessages = git log --branches --tags --format='%h' --grep="$w" -i 2>$null
        if ($inMessages) {
            $findings += "commit messages  - $(@($inMessages).Count) message(s) contain an entry from the private word list: $($inMessages -join ', ')"
        }
    }
}

if ($findings.Count -gt 0) {
    Write-Output ""
    Write-Output "REFUSED - this would put private data into a public repository:"
    Write-Output ""
    $findings | Select-Object -Unique | ForEach-Object { Write-Output "  $_" }
    Write-Output ""
    Write-Output "Fix it, or if a finding is wrong, say why in the commit and use --no-verify."
    exit 1
}

Write-Output "No private data found in $checked item(s)."
exit 0
