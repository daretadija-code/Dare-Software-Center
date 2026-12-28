# ============================================================================
# Dare Software Center 1.0.0 — Complete Release Build Script
# Builds self-contained x64 app, Portable.zip, and Inno Setup Setup.exe
# ============================================================================

$ErrorActionPreference = "Stop"
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$Csproj      = Join-Path $ProjectRoot "src\DareSoftwareCenter\DareSoftwareCenter.csproj"
$TestCsproj  = Join-Path $ProjectRoot "tests\DareSoftwareCenter.Tests\DareSoftwareCenter.Tests.csproj"
$PayloadDir  = Join-Path $ProjectRoot "Installer\Payload"
$PortableDir = Join-Path $ProjectRoot "Portable"
$ReleaseDir  = Join-Path $ProjectRoot "Release"
$IssPath     = Join-Path $ProjectRoot "Installer\DareSoftwareCenter.iss"

Write-Host "[1/5] Running automated tests..." -ForegroundColor Cyan
dotnet test $TestCsproj
if ($LASTEXITCODE -ne 0) { throw "Unit tests failed!" }

Write-Host "[2/5] Publishing self-contained win-x64 Release..." -ForegroundColor Cyan
if (Test-Path $PayloadDir) { Remove-Item $PayloadDir -Recurse -Force }
dotnet publish $Csproj -c Release -r win-x64 --self-contained true -p:DebugType=none -p:DebugSymbols=false -o $PayloadDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed!" }

foreach ($doc in @("LICENSE", "README.md", "UPUTSTVO_ZA_KORISNIKE.txt", "CHANGELOG.md", "VERSION.txt")) {
    $srcDoc = Join-Path $ProjectRoot $doc
    if (Test-Path $srcDoc) { Copy-Item $srcDoc -Destination $PayloadDir -Force }
}

Write-Host "[3/5] Preparing Portable folder..." -ForegroundColor Cyan
if (Test-Path $PortableDir) { Remove-Item $PortableDir -Recurse -Force }
New-Item -ItemType Directory -Path $PortableDir -Force | Out-Null
Copy-Item -Path "$PayloadDir\*" -Destination $PortableDir -Recurse -Force
Set-Content -Path (Join-Path $PortableDir "portable.flag") -Value "Dare Software Center 1.0.0 Portable Mode" -Encoding UTF8

Write-Host "[4/5] Packing Dare Software Center Portable.zip..." -ForegroundColor Cyan
New-Item -ItemType Directory -Path $ReleaseDir -Force | Out-Null
$ZipPath = Join-Path $ReleaseDir "Dare Software Center Portable.zip"
if (Test-Path $ZipPath) { Remove-Item $ZipPath -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($PortableDir, $ZipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)

Write-Host "[5/5] Compiling Dare Software Center Setup.exe via Inno Setup..." -ForegroundColor Cyan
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

Write-Host "DONE! Release files:" -ForegroundColor Green
Get-ChildItem $ReleaseDir | Format-Table Name, Length, LastWriteTime -AutoSize
