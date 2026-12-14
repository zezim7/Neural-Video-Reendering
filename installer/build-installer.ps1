<#
.SYNOPSIS
    Builds the Windows Inno Setup installer for Video NR (NVIDIA or AMD).
#>
param(
    [ValidateSet('NVIDIA', 'AMD')]
    [string]$Vendor = 'NVIDIA',
    [string]$Version,
    [string]$PublishDir,
    [string]$OutputDir,
    [string]$OutputBaseName
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

if (-not $Version) {
    [xml]$csproj = Get-Content (Join-Path $root 'App\VideoNR.csproj')
    $Version = $csproj.Project.PropertyGroup.Version.Trim()
}

if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Invalid installer version '$Version'. Expected MAJOR.MINOR.PATCH."
}

if (-not $PublishDir) { $PublishDir = Join-Path $root "dist\stage\$Vendor" }
if (-not $OutputDir) { $OutputDir = Join-Path $root 'dist' }
if (-not $OutputBaseName) { $OutputBaseName = "VideoNR-$Vendor-Setup-win-x64" }

$publishFull = [System.IO.Path]::GetFullPath($PublishDir)
$outputFull = [System.IO.Path]::GetFullPath($OutputDir)

if (-not (Test-Path (Join-Path $publishFull 'VideoNR.exe'))) {
    throw "Published VideoNR.exe was not found in '$publishFull'."
}

if (-not (Test-Path (Join-Path $publishFull 'Engine.exe'))) {
    throw "Published Engine.exe was not found in '$publishFull'."
}

if (-not (Test-Path (Join-Path $publishFull 'motor'))) {
    throw "Bundled motor directory was not found in '$publishFull'."
}

function Find-Iscc {
    $cmd = Get-Command iscc -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }

    foreach ($candidate in @(
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'))) {
        if ($candidate -and (Test-Path $candidate)) { return $candidate }
    }

    throw 'Inno Setup 6 compiler (ISCC.exe) was not found. Install Inno Setup 6 or add iscc.exe to PATH.'
}

New-Item -ItemType Directory -Force $outputFull | Out-Null
$iscc = Find-Iscc
$iss = Join-Path $PSScriptRoot 'VideoNR.iss'

Write-Host "Building installer $OutputBaseName.exe ($Version, $Vendor) using $iscc"
& $iscc "/DAppVersion=$Version" "/DGpuVendor=$Vendor" "/DPublishDir=$publishFull" "/DOutputDir=$outputFull" "/DOutputBaseName=$OutputBaseName" $iss
if ($LASTEXITCODE -ne 0) {
    throw "ISCC.exe failed with exit code $LASTEXITCODE."
}

$outputExe = Join-Path $outputFull "$OutputBaseName.exe"
if (-not (Test-Path $outputExe)) {
    throw "Installer was not generated at '$outputExe'."
}

$sizeMb = [math]::Round((Get-Item $outputExe).Length / 1MB, 1)
Write-Host "Installer created: $outputExe ($sizeMb MB)"
