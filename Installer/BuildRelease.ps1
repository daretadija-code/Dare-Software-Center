# ============================================================================
# Dare Software Center 4.2 — Complete Release Build Script
# Builds self-contained x64 app, Portable.zip, Inno Setup Setup.exe,
# SHA256SUMS.txt, and update-manifest.json (aligned with Dare World Radio)
# ============================================================================

param(
    [switch]$NoRestore
)

$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$VersionFile = Join-Path $ProjectRoot "VERSION.txt"
$AppVersion  = (Get-Content -Path $VersionFile -Raw).Trim()
$Csproj      = Join-Path $ProjectRoot "src\DareSoftwareCenter\DareSoftwareCenter.csproj"
$TestCsproj  = Join-Path $ProjectRoot "tests\DareSoftwareCenter.Tests\DareSoftwareCenter.Tests.csproj"
$PayloadDir  = Join-Path $ProjectRoot "Installer\Payload"
$PortableDir = Join-Path $ProjectRoot "Portable"
$ReleaseDir  = Join-Path $ProjectRoot "Release"
$IssPath     = Join-Path $ProjectRoot "Installer\DareSoftwareCenter.iss"

Write-Host "=== Building Dare Software Center $AppVersion ===" -ForegroundColor Magenta

Write-Host "[1/6] Running automated tests..." -ForegroundColor Cyan
$testArgs = @("test", $TestCsproj)
if ($NoRestore) { $testArgs += "--no-restore" }
& dotnet @testArgs
if ($LASTEXITCODE -ne 0) { throw "Unit tests failed!" }

Write-Host "[2/6] Publishing self-contained win-x64 Release..." -ForegroundColor Cyan
if (Test-Path $PayloadDir) { Remove-Item $PayloadDir -Recurse -Force }
$pubArgs = @("publish", $Csproj, "-c", "Release", "-r", "win-x64", "--self-contained", "true", "-p:DebugType=none", "-p:DebugSymbols=false", "-o", $PayloadDir)
if ($NoRestore) { $pubArgs += "--no-restore" }
& dotnet @pubArgs
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed!" }

foreach ($doc in @("LICENSE", "README.md", "UPUTSTVO_ZA_KORISNIKE.txt", "CHANGELOG.md", "VERSION.txt")) {
    $srcDoc = Join-Path $ProjectRoot $doc
    if (Test-Path $srcDoc) { Copy-Item $srcDoc -Destination $PayloadDir -Force }
}

Write-Host "[3/6] Preparing Portable folder..." -ForegroundColor Cyan
if (Test-Path $PortableDir) { Remove-Item $PortableDir -Recurse -Force }
New-Item -ItemType Directory -Path $PortableDir -Force | Out-Null
Copy-Item -Path "$PayloadDir\*" -Destination $PortableDir -Recurse -Force
Set-Content -Path (Join-Path $PortableDir "portable.flag") -Value "Dare Software Center $AppVersion Portable Mode" -Encoding UTF8

Write-Host "[4/6] Packing Dare Software Center $AppVersion Portable.zip..." -ForegroundColor Cyan
if (Test-Path $ReleaseDir) { Remove-Item $ReleaseDir -Recurse -Force }
New-Item -ItemType Directory -Path $ReleaseDir -Force | Out-Null
$ZipFileName = "Dare Software Center $AppVersion Portable.zip"
$ZipPath     = Join-Path $ReleaseDir $ZipFileName
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($PortableDir, $ZipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)

Write-Host "[5/6] Compiling Dare Software Center $AppVersion Setup.exe via Inno Setup..." -ForegroundColor Cyan
$iscc = (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
if (-not $iscc) {
    $candidates = @(
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe"
    )
    $iscc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $iscc) { throw "ISCC.exe (Inno Setup 6) not found!" }

& $iscc $IssPath
if ($LASTEXITCODE -ne 0) { throw "Inno Setup compilation failed!" }

Write-Host "[6/6] Generating SHA256SUMS.txt and update-manifest.json..." -ForegroundColor Cyan
$SetupFileName = "Dare Software Center $AppVersion Setup.exe"
$SetupPath     = Join-Path $ReleaseDir $SetupFileName
if (-not (Test-Path $SetupPath)) { throw "Expected Setup EXE not found at $SetupPath" }
if (-not (Test-Path $ZipPath))   { throw "Expected Portable ZIP not found at $ZipPath" }

$setupHash    = (Get-FileHash -Path $SetupPath -Algorithm SHA256).Hash.ToUpperInvariant()
$portableHash = (Get-FileHash -Path $ZipPath   -Algorithm SHA256).Hash.ToUpperInvariant()
$setupSize    = (Get-Item $SetupPath).Length
$portableSize = (Get-Item $ZipPath).Length

$ghSetupName    = $SetupFileName -replace ' ', '.'
$ghPortableName = $ZipFileName   -replace ' ', '.'
$publishedAtUtc = [DateTime]::UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
$releaseNotes   = "Dare Software Center ${AppVersion}: kompletan sistem automatskog ažuriranja po principu i logici aplikacije Dare World Radio — višeslojna provera novih verzija preko GitHub Releases (direktan update-manifest.json bez API ograničenja + GitHub API + redirect fallback), nastavljivo preuzimanje sa obaveznom SHA-256 i PE/ZIP proverom, tiha instalacija bez čarobnjaka i automatsko Portable ažuriranje sa rezervnom kopijom i automatskim vraćanjem (rollback) u slučaju greške, provera nakon ažuriranja sa automatskim čišćenjem starih paketa i pristupačni modalni dijalozi za NVDA i JAWS na svih 27 jezika."

$shaContent = @(
    "$setupHash  $ghSetupName"
    "$portableHash  $ghPortableName"
) -join "`n"
[System.IO.File]::WriteAllText((Join-Path $ReleaseDir "SHA256SUMS.txt"), ($shaContent + "`n"), (New-Object System.Text.UTF8Encoding($false)))

# Dual-schema update-manifest.json:
# - Dare World Radio standard flat fields (schema_version, platform, version, tag_name, setup_file/sha256/size_bytes, portable_file/sha256/size_bytes, release_notes)
# - Backward-compatible nested fields (tag, releaseUrl, notes, setup, portable) so existing 3.2 installations upgrade smoothly to 4.2
$manifestObj = [ordered]@{
    schema_version      = 1
    platform            = "windows"
    version             = $AppVersion
    tag_name            = "v$AppVersion"
    published_at_utc    = $publishedAtUtc
    prerelease          = $false
    setup_file          = $ghSetupName
    setup_sha256        = $setupHash
    setup_size_bytes    = $setupSize
    portable_file       = $ghPortableName
    portable_sha256     = $portableHash
    portable_size_bytes = $portableSize
    release_notes       = $releaseNotes
    tag                 = "v$AppVersion"
    releaseUrl          = "https://github.com/daretadija-code/Dare-Software-Center/releases/tag/v$AppVersion"
    notes               = $releaseNotes
    setup               = [ordered]@{
        fileName    = $ghSetupName
        downloadUrl = "https://github.com/daretadija-code/Dare-Software-Center/releases/download/v$AppVersion/$ghSetupName"
        sha256      = $setupHash
        sizeBytes   = $setupSize
    }
    portable            = [ordered]@{
        fileName    = $ghPortableName
        downloadUrl = "https://github.com/daretadija-code/Dare-Software-Center/releases/download/v$AppVersion/$ghPortableName"
        sha256      = $portableHash
        sizeBytes   = $portableSize
    }
}

$manifestJson = $manifestObj | ConvertTo-Json -Depth 5
[System.IO.File]::WriteAllText((Join-Path $ReleaseDir "update-manifest.json"), $manifestJson, (New-Object System.Text.UTF8Encoding($false)))

Write-Host "DONE! Release files:" -ForegroundColor Green
Get-ChildItem $ReleaseDir | Format-Table Name, Length, LastWriteTime -AutoSize
