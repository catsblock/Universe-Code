param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('win-x86', 'win-x64', 'win-arm64')]
    [string]$Runtime,
    [ValidateSet('All', 'StageInner', 'PackageFromStage')]
    [string]$Mode = 'All',
    [string]$Configuration = 'Release',
    [string]$OutputDir = 'artifacts',
    [string]$ExpectedVersion = '',
    [switch]$RequireSignedInner
)

$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$expectedArch = switch ($Runtime) {
    'win-x86'   { 'x86' }
    'win-x64'   { 'x64' }
    'win-arm64' { 'arm64' }
}

if ([string]::IsNullOrWhiteSpace($ExpectedVersion)) {
    [xml]$buildProps = Get-Content (Join-Path $repoRoot 'Directory.Build.props')
    $ExpectedVersion = $buildProps.Project.PropertyGroup.Version
}

$verifyArchScript = Join-Path $repoRoot 'scripts\validation\verify-pe-arch.ps1'
$verifySigScript = Join-Path $repoRoot 'scripts\validation\verify-authenticode.ps1'
$outRoot = Join-Path $repoRoot $OutputDir
$stageApp = Join-Path $outRoot "stage-$Runtime"
$innerZip = Join-Path $outRoot "signpath-inner-$Runtime.zip"
$innerStageDir = Join-Path $outRoot "signpath-inner-stage-$Runtime"
$portableStage = Join-Path $outRoot "portable-stage-$Runtime"
$setupZip = Join-Path $outRoot "signpath-setup-$Runtime.zip"
$setupStageDir = Join-Path $outRoot "signpath-setup-stage-$Runtime"
$payloadZip = Join-Path $repoRoot 'installer\UniverseWidgets.Installer\payload.zip'

New-Item -ItemType Directory -Path $outRoot -Force | Out-Null

function Get-ProjectBinaryPaths([string]$root) {
    $list = New-Object System.Collections.Generic.List[string]
    foreach ($file in Get-ChildItem -Path $root -File) {
        if ($file.Name -eq 'UniverseWidgets.exe' -or
            $file.Name -eq 'UniverseWidgets-Uninstall.exe' -or
            $file.Name -eq 'UniverseWidgets.dll' -or
            $file.Name -like 'UniverseWidgets.*.dll') {
            $list.Add($file.FullName)
        }
    }
    return $list.ToArray()
}

if ($Mode -eq 'All' -or $Mode -eq 'StageInner') {
    if (Test-Path $stageApp) { Remove-Item $stageApp -Recurse -Force }
    New-Item -ItemType Directory -Path $stageApp -Force | Out-Null

    Write-Output "=== Publishing UniverseWidgets.App ($Runtime) ==="
    dotnet publish (Join-Path $repoRoot 'src\UniverseWidgets.App\UniverseWidgets.App.csproj') `
        -c $Configuration -r $Runtime --self-contained true `
        -p:PublishSingleFile=false -o $stageApp --nologo
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish App failed ($LASTEXITCODE)" }

    Write-Output "=== Publishing UniverseWidgets.Uninstaller ($Runtime) ==="
    dotnet publish (Join-Path $repoRoot 'installer\UniverseWidgets.Uninstaller\UniverseWidgets.Uninstaller.csproj') `
        -c $Configuration -r $Runtime --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -o $stageApp --nologo
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish Uninstaller failed ($LASTEXITCODE)" }

    foreach ($doc in @('LICENSE', 'COMPATIBILITY.md', 'README.md', 'CODE_SIGNING_POLICY.md')) {
        $src = Join-Path $repoRoot $doc
        if (Test-Path $src) { Copy-Item $src $stageApp -Force }
    }
    $tpSrc = Join-Path $repoRoot 'third_party\licenses'
    if (Test-Path $tpSrc) {
        Copy-Item $tpSrc (Join-Path $stageApp 'third_party\licenses') -Recurse -Force
    }

    & $verifyArchScript -Path (Join-Path $stageApp 'UniverseWidgets.exe') -Expected $expectedArch
    & $verifyArchScript -Path (Join-Path $stageApp 'UniverseWidgets-Uninstall.exe') -Expected $expectedArch

    [string[]]$projectBins = @(Get-ProjectBinaryPaths $stageApp)
    if ($projectBins.Count -eq 0) { throw 'No project binaries found in stage directory.' }

    & $verifySigScript -Paths $projectBins -ExpectedVersion $ExpectedVersion -AllowUnsignedReport

    if (Test-Path $innerStageDir) { Remove-Item $innerStageDir -Recurse -Force }
    New-Item -ItemType Directory -Path $innerStageDir -Force | Out-Null
    foreach ($bin in $projectBins) {
        Copy-Item $bin $innerStageDir -Force
    }

    if (Test-Path $innerZip) { Remove-Item $innerZip -Force }
    Compress-Archive -Path (Join-Path $innerStageDir '*') -DestinationPath $innerZip -CompressionLevel Optimal
    Remove-Item $innerStageDir -Recurse -Force

    Write-Output "STAGED inner binaries for ${Runtime}: $innerZip ($($projectBins.Count) project file(s))"
}

if ($Mode -eq 'StageInner') {
    exit 0
}

if (-not (Test-Path $stageApp)) {
    throw "Stage directory not found: $stageApp. Run with -Mode StageInner first."
}

[string[]]$stagedProjectBins = @(Get-ProjectBinaryPaths $stageApp)
if ($stagedProjectBins.Count -eq 0) { throw 'No project binaries found in stage directory.' }

Write-Output "=== Verifying staged project binaries ($Runtime, RequireSignedInner=$RequireSignedInner) ==="
& $verifyArchScript -Path (Join-Path $stageApp 'UniverseWidgets.exe') -Expected $expectedArch
& $verifyArchScript -Path (Join-Path $stageApp 'UniverseWidgets-Uninstall.exe') -Expected $expectedArch
if ($RequireSignedInner) {
    & $verifySigScript -Paths $stagedProjectBins -ExpectedVersion $ExpectedVersion -RequireValidSignature
}
else {
    & $verifySigScript -Paths $stagedProjectBins -ExpectedVersion $ExpectedVersion -AllowUnsignedReport
}

Write-Output "=== Generating payload.manifest.json ($ExpectedVersion) ==="
$manifestFiles = New-Object System.Collections.Generic.List[object]
foreach ($file in Get-ChildItem -Path $stageApp -File -Recurse) {
    if ($file.Name -eq 'payload.manifest.json') { continue }
    $rel = $file.FullName.Substring($stageApp.Length + 1).Replace('\', '/')
    $hash = (Get-FileHash -Path $file.FullName -Algorithm SHA256).Hash
    $manifestFiles.Add(@{
        relativePath = $rel
        sha256       = $hash
        sizeBytes    = $file.Length
    })
}
$manifestObj = @{
    product           = 'Universe Widgets By CatsBlock'
    version           = $ExpectedVersion
    runtimeIdentifier = $Runtime
    files             = $manifestFiles.ToArray()
}
$manifestJson = $manifestObj | ConvertTo-Json -Depth 6
[System.IO.File]::WriteAllText((Join-Path $stageApp 'payload.manifest.json'), $manifestJson, [System.Text.Encoding]::UTF8)

Write-Output "=== Packaging Portable ZIP ($Runtime) ==="
if (Test-Path $portableStage) { Remove-Item $portableStage -Recurse -Force }
Copy-Item $stageApp $portableStage -Recurse -Force
[System.IO.File]::WriteAllText((Join-Path $portableStage 'portable.mode'), 'portable', [System.Text.Encoding]::ASCII)
$portableZip = Join-Path $outRoot "UniverseWidgets-Portable-$Runtime.zip"
if (Test-Path $portableZip) { Remove-Item $portableZip -Force }
Compress-Archive -Path (Join-Path $portableStage '*') -DestinationPath $portableZip -CompressionLevel Optimal
Remove-Item $portableStage -Recurse -Force

Write-Output "=== Embedding payload.zip and Publishing Setup ($Runtime) ==="
if (Test-Path $payloadZip) { Remove-Item $payloadZip -Force }
Compress-Archive -Path (Join-Path $stageApp '*') -DestinationPath $payloadZip -CompressionLevel Optimal

$setupOut = Join-Path $outRoot "setup-$Runtime"
if (Test-Path $setupOut) { Remove-Item $setupOut -Recurse -Force }
try {
    dotnet publish (Join-Path $repoRoot 'installer\UniverseWidgets.Installer\UniverseWidgets.Installer.csproj') `
        -c $Configuration -r $Runtime --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -o $setupOut --nologo
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish Installer failed ($LASTEXITCODE)" }
}
finally {
    if (Test-Path $payloadZip) { Remove-Item $payloadZip -Force }
}

$setupExeSrc = Join-Path $setupOut 'UniverseWidgets-Setup.exe'
$setupExeDst = Join-Path $outRoot "UniverseWidgets-Setup-$Runtime.exe"
Copy-Item $setupExeSrc $setupExeDst -Force
& $verifyArchScript -Path $setupExeDst -Expected $expectedArch
& $verifySigScript -Paths @($setupExeDst) -ExpectedVersion $ExpectedVersion -AllowUnsignedReport

if (Test-Path $setupStageDir) { Remove-Item $setupStageDir -Recurse -Force }
New-Item -ItemType Directory -Path $setupStageDir -Force | Out-Null
Copy-Item $setupExeDst $setupStageDir -Force
if (Test-Path $setupZip) { Remove-Item $setupZip -Force }
Compress-Archive -Path (Join-Path $setupStageDir '*') -DestinationPath $setupZip -CompressionLevel Optimal
Remove-Item $setupStageDir -Recurse -Force

Write-Output "=== Generating SHA-256 checksums ==="
foreach ($artifact in @($setupExeDst, $portableZip)) {
    $h = (Get-FileHash -Path $artifact -Algorithm SHA256).Hash
    $name = [System.IO.Path]::GetFileName($artifact)
    [System.IO.File]::WriteAllText("$artifact.sha256", "$h  $name`n", [System.Text.Encoding]::ASCII)
}

Write-Output "DONE packaging ${Runtime}: $setupExeDst and $portableZip"
