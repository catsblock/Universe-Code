param(
    [Parameter(Mandatory = $true)]
    [string[]]$Paths,
    [string]$ExpectedProduct = 'Universe Widgets By CatsBlock',
    [string]$ExpectedCompany = 'CatsBlock Corporation',
    [string]$ExpectedVersion = '',
    [switch]$RequireValidSignature,
    [switch]$AllowUnsignedReport
)

$ErrorActionPreference = 'Stop'

$targets = New-Object System.Collections.Generic.List[string]
foreach ($p in $Paths) {
    if (Test-Path $p) {
        $item = Get-Item $p
        if ($item.PSIsContainer) {
            foreach ($f in Get-ChildItem -Path $p -File -Include '*.exe', '*.dll' -Recurse) {
                $targets.Add($f.FullName)
            }
        }
        else {
            $targets.Add($item.FullName)
        }
    }
    else {
        throw "Verification target not found: $p"
    }
}

if ($targets.Count -eq 0) {
    throw 'No executable or DLL targets found to verify.'
}

$errors = New-Object System.Collections.Generic.List[string]

foreach ($file in $targets) {
    $name = [System.IO.Path]::GetFileName($file)
    $vi = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($file)

    if (-not [string]::IsNullOrEmpty($ExpectedProduct) -and $vi.ProductName -ne $ExpectedProduct) {
        $errors.Add("${name}: ProductName mismatch (expected '$ExpectedProduct', got '$($vi.ProductName)').")
    }
    if (-not [string]::IsNullOrEmpty($ExpectedCompany) -and $vi.CompanyName -ne $ExpectedCompany) {
        $errors.Add("${name}: CompanyName mismatch (expected '$ExpectedCompany', got '$($vi.CompanyName)').")
    }
    if (-not [string]::IsNullOrEmpty($ExpectedVersion)) {
        $normalizedProduct = ($vi.ProductVersion -split '\+')[0]
        if ($normalizedProduct -ne $ExpectedVersion) {
            $errors.Add("${name}: ProductVersion mismatch (expected '$ExpectedVersion', got '$($vi.ProductVersion)').")
        }
    }

    $sig = Get-AuthenticodeSignature -FilePath $file
    $signer = if ($sig.SignerCertificate) { $sig.SignerCertificate.Subject } else { 'None' }
    $ts = if ($sig.TimeStamperCertificate) { $sig.TimeStamperCertificate.Subject } else { 'None' }

    Write-Output "FILE: $name | Product='$($vi.ProductName)' | Company='$($vi.CompanyName)' | Version='$($vi.ProductVersion)' | SignatureStatus=$($sig.Status) | Signer='$signer' | Timestamp='$ts'"

    if ($RequireValidSignature) {
        if ($sig.Status -ne 'Valid') {
            $errors.Add("${name}: Authenticode signature status is '$($sig.Status)' ($($sig.StatusMessage)).")
        }
        if (-not $sig.SignerCertificate) {
            $errors.Add("${name}: Missing signer certificate.")
        }
        if (-not $sig.TimeStamperCertificate) {
            $errors.Add("${name}: Missing timestamp certificate.")
        }
    }
    elseif (-not $AllowUnsignedReport -and $sig.Status -ne 'Valid' -and $sig.Status -ne 'NotSigned') {
        $errors.Add("${name}: Unexpected Authenticode status '$($sig.Status)' ($($sig.StatusMessage)).")
    }
}

if ($errors.Count -gt 0) {
    Write-Output "AUTHENTICODE VERIFICATION: FAIL ($($errors.Count) issue(s))"
    foreach ($err in $errors) {
        Write-Output "  - $err"
    }
    exit 1
}

Write-Output "AUTHENTICODE VERIFICATION: PASS ($($targets.Count) file(s) checked, RequireValidSignature=$RequireValidSignature)"
