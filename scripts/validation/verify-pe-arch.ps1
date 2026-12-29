param(
    [Parameter(Mandatory = $true)]
    [string]$Path,
    [Parameter(Mandatory = $true)]
    [ValidateSet('x86', 'x64', 'arm64', 'arm64ec')]
    [string]$Expected
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
    throw "Binary not found: $Path"
}

$fs = [System.IO.File]::OpenRead($Path)
try {
    $br = New-Object System.IO.BinaryReader($fs)
    $mz = $br.ReadUInt16()
    if ($mz -ne 0x5A4D) {
        throw "Not a valid PE binary (missing MZ header): $Path"
    }
    $fs.Position = 0x3C
    $peOffset = $br.ReadUInt32()
    $fs.Position = $peOffset
    $peSig = $br.ReadUInt32()
    if ($peSig -ne 0x00004550) {
        throw "Not a valid PE binary (missing PE signature): $Path"
    }
    $machine = $br.ReadUInt16()
} finally {
    $fs.Dispose()
}

$expectedMap = @{
    'x86'     = 0x014C
    'x64'     = 0x8664
    'arm64'   = 0xAA64
    'arm64ec' = 0xA641
}

$actualName = switch ($machine) {
    0x014C { 'x86' }
    0x8664 { 'x64' }
    0xAA64 { 'arm64' }
    0xA641 { 'arm64ec' }
    default { "unknown(0x$($machine.ToString('X4')))" }
}

if ($machine -ne $expectedMap[$Expected]) {
    throw "ARCHITECTURE MISMATCH for '$Path': expected $Expected (0x$($expectedMap[$Expected].ToString('X4'))), actual $actualName (0x$($machine.ToString('X4')))."
}

Write-Output "VERIFIED PE ARCH: $Path -> $actualName (0x$($machine.ToString('X4')))"
