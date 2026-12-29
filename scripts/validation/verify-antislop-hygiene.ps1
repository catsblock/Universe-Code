param(
    [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
)

$ErrorActionPreference = 'Stop'

$failures = New-Object System.Collections.Generic.List[string]
$excludedDir = '(^|[\\/])(\.git|bin|obj|publish|artifacts|TestResults|third_party)([\\/]|$)'

$files = Get-ChildItem -Path $RepoRoot -File -Recurse | Where-Object {
    $rel = $_.FullName.Substring($RepoRoot.Length + 1)
    if ($rel -match $excludedDir) { return $false }
    return $_.Extension -in @('.cs', '.xaml', '.json', '.md', '.yml', '.yaml', '.ps1', '.props', '.csproj', '.xml')
}

$emDash = [char]0x2014
$secretRegex = 'github_pat_[A-Za-z0-9_]{20,}|ghp_[A-Za-z0-9]{30,}'
$bannerRegex = '(?m)^\s*//\s*={5,}|^\s*//\s*-{5,}\s*[A-Z]{3,}'
$emojiRegex = '[\uD83C-\uDBFF][\uDC00-\uDFFF]'

foreach ($f in $files) {
    $rel = $f.FullName.Substring($RepoRoot.Length + 1).Replace('\', '/')
    $text = [System.IO.File]::ReadAllText($f.FullName)

    if ($text -match $secretRegex) {
        $failures.Add("SECRET DETECTED in $rel")
    }

    if ($text.Contains($emDash)) {
        $failures.Add("EM DASH (R-02) detected in $rel")
    }

    if ($f.Extension -in @('.cs', '.xaml', '.json', '.md') -and $text -match $emojiRegex) {
        $failures.Add("EMOJI detected in $rel")
    }

    if ($f.Extension -eq '.cs' -and $text -match $bannerRegex) {
        $failures.Add("DECORATIVE BANNER COMMENT detected in $rel")
    }
}

if ($failures.Count -gt 0) {
    Write-Output "ANTI-SLOP HYGIENE CHECK: FAIL ($($failures.Count) findings)"
    foreach ($fail in $failures) {
        Write-Output "  - $fail"
    }
    exit 1
}

Write-Output "ANTI-SLOP HYGIENE CHECK: PASS ($($files.Count) files scanned)"
