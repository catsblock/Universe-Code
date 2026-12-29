param([string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path)
$ErrorActionPreference = 'Stop'
$targets = @('bin', 'obj', 'artifacts', 'publish', 'TestResults')
Get-ChildItem -Path $RepoRoot -Directory -Recurse | Where-Object { $targets -contains $_.Name } | ForEach-Object {
    Write-Output "Removing $($_.FullName)"
    Remove-Item $_.FullName -Recurse -Force
}
