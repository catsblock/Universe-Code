param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('win-x86', 'win-x64', 'win-arm64')]
    [string]$Runtime,
    [string]$Configuration = 'Release',
    [string]$OutputDir = 'artifacts'
)

$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$expectedArch = switch ($Runtime) {
    'win-x86'   { 'x86' }
    'win-x64'   { 'x64' }
    'win-arm64' { 'arm64' }
}

$verifyScript = Join-Path $repoRoot 'scripts\validation\verify-pe-arch.ps1'
$outRoot = Join-Path $repoRoot $OutputDir
$stageApp = Join-Path $outRoot "stage-$Runtime"
$portableStage = Join-Path $outRoot "portable-stage-$Runtime"
$payloadZip = Join-Path $repoRoot 'installer\UniverseWidgets.Installer\payload.zip'

if (Test-Path $stageApp) { Remove-Item $stageApp -Recurse -Force }
if (Test-Path $portableStage) { Remove-Item $portableStage -Recurse -Force }
New-Item -ItemType Directory -Path $stageApp -Force | Out-Null
New-Item -ItemType Directory -Path $outRoot -Force | Out-Null

Write-Output "=== Publishing UniverseWidgets.App ($Runtime) ==="
dotnet publish (Join-Path $repoRoot 'src\UniverseWidgets.App\UniverseWidgets.App.csproj') `
    -c $Configuration -r $Runtime --self-contained true `
    -p:PublishSingleFile=false -o $stageApp --nologo

Write-Output "=== Publishing UniverseWidgets.Uninstaller ($Runtime) ==="
dotnet publish (Join-Path $repoRoot 'installer\UniverseWidgets.Uninstaller\UniverseWidgets.Uninstaller.csproj') `
    -c $Configuration -r $Runtime --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $stageApp --nologo

foreach ($doc in @('LICENSE', 'COMPATIBILITY.md', 'README.md')) {
    $src = Join-Path $repoRoot $doc
    if (Test-Path $src) { Copy-Item $src $stageApp -Force }
}
$tpSrc = Join-Path $repoRoot 'third_party\licenses'
if (Test-Path $tpSrc) {
    Copy-Item $tpSrc (Join-Path $stageApp 'third_party\licenses') -Recurse -Force
}

& $verifyScript -Path (Join-Path $stageApp 'UniverseWidgets.exe') -Expected $expectedArch
& $verifyScript -Path (Join-Path $stageApp 'UniverseWidgets-Uninstall.exe') -Expected $expectedArch

Write-Output "=== Generating payload.manifest.json ==="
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
    version           = '1.0.0'
    runtimeIdentifier = $Runtime
    files             = $manifestFiles.ToArray()
}
$manifestJson = $manifestObj | ConvertTo-Json -Depth 6
[System.IO.File]::WriteAllText((Join-Path $stageApp 'payload.manifest.json'), $manifestJson, [System.Text.Encoding]::UTF8)

Write-Output "=== Packaging Portable ZIP ($Runtime) ==="
Copy-Item $stageApp $portableStage -Recurse -Force
[System.IO.File]::WriteAllText((Join-Path $portableStage 'portable.mode'), 'portable', [System.Text.Encoding]::ASCII)
$portableZip = Join-Path $outRoot "UniverseWidgets-Portable-$Runtime.zip"
if (Test-Path $portableZip) { Remove-Item $portableZip -Force }
Compress-Archive -Path (Join-Path $portableStage '*') -DestinationPath $portableZip -CompressionLevel Optimal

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
} finally {
    if (Test-Path $payloadZip) { Remove-Item $payloadZip -Force }
}

$setupExeSrc = Join-Path $setupOut 'UniverseWidgets-Setup.exe'
$setupExeDst = Join-Path $outRoot "UniverseWidgets-Setup-$Runtime.exe"
Copy-Item $setupExeSrc $setupExeDst -Force
& $verifyScript -Path $setupExeDst -Expected $expectedArch

Write-Output "=== Generating SHA-256 checksums ==="
foreach ($artifact in @($setupExeDst, $portableZip)) {
    $h = (Get-FileHash -Path $artifact -Algorithm SHA256).Hash
    $name = [System.IO.Path]::GetFileName($artifact)
    [System.IO.File]::WriteAllText("$artifact.sha256", "$h  $name`n", [System.Text.Encoding]::ASCII)
}

Write-Output "DONE packaging ${Runtime}: $setupExeDst and $portableZip"
