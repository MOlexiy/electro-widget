param(
    [switch]$SelfSign
)

$ErrorActionPreference = 'Stop'

$dotnet = if (Get-Command dotnet -ErrorAction SilentlyContinue) {
    $userDotnet = Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'
    if (Test-Path $userDotnet) { $userDotnet } else { 'dotnet' }
} else {
    Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'
}

$distDir = Join-Path $PSScriptRoot 'dist'
$tempBuildRoot = Join-Path ([System.IO.Path]::GetTempPath()) "taskbar-widget-publish-$([Guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Force -Path $distDir | Out-Null

try {
    Write-Host "1/3 Publishing KyivElectroWidget (standalone single-file win-x64)..." -ForegroundColor Cyan
    $kyivOut = Join-Path $tempBuildRoot 'kyiv'
    & $dotnet publish "$PSScriptRoot\kyiv-region-widget\src\KyivElectroWidget.App\KyivElectroWidget.App.csproj" `
        -c Release `
        -r win-x64 `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:DebugType=None `
        -p:DebugSymbols=false `
        -o $kyivOut
    if ($LASTEXITCODE -ne 0) { throw "KyivElectroWidget publish failed with exit code $LASTEXITCODE" }

    $kyivExe = Join-Path $distDir 'KyivElectroWidget-win-x64.exe'
    Copy-Item (Join-Path $kyivOut 'KyivElectroWidget.exe') $kyivExe -Force

    Write-Host "2/3 Publishing CherkasyElectroWidget (standalone single-file win-x64)..." -ForegroundColor Cyan
    $cherkasyOut = Join-Path $tempBuildRoot 'cherkasy'
    $cherkasyTempObj = Join-Path $tempBuildRoot 'cherkasy-bin\'
    & $dotnet publish "$PSScriptRoot\src\CherkasyElectroWidget.App\CherkasyElectroWidget.App.csproj" `
        -c Release `
        -r win-x64 `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:DebugType=None `
        -p:DebugSymbols=false `
        -p:BaseOutputPath=$cherkasyTempObj `
        -o $cherkasyOut
    if ($LASTEXITCODE -ne 0) { throw "CherkasyElectroWidget publish failed with exit code $LASTEXITCODE" }

    $cherkasyExe = Join-Path $distDir 'CherkasyElectroWidget-win-x64.exe'
    Copy-Item (Join-Path $cherkasyOut 'CherkasyElectroWidget.exe') $cherkasyExe -Force

    $checksumsFile = Join-Path $distDir 'SHA256SUMS.txt'
    $certFile = Join-Path $distDir 'MOlexiy-TaskbarWidget.cer'
    $hasTrustedPfx = -not [string]::IsNullOrWhiteSpace($env:CODESIGN_PFX_BASE64)

    if ($hasTrustedPfx -or $SelfSign) {
        Write-Host "3/3 Signing executables & generating SHA256SUMS.txt..." -ForegroundColor Cyan
        & "$PSScriptRoot\scripts\sign-executables.ps1" `
            -Files @($kyivExe, $cherkasyExe) `
            -PfxBase64 $env:CODESIGN_PFX_BASE64 `
            -PfxPassword $env:CODESIGN_PFX_PASSWORD `
            -ExportCertPath $(if ($SelfSign) { $certFile } else { '' }) `
            -ChecksumsPath $checksumsFile
    }
    else {
        if (Test-Path $certFile) {
            Remove-Item $certFile -Force -ErrorAction SilentlyContinue
        }
        Write-Host "3/3 Generating SHA256SUMS.txt (clean PE build - no untrusted self-signed cert)..." -ForegroundColor Cyan
        $lines = @($kyivExe, $cherkasyExe) | ForEach-Object {
            "$((Get-FileHash -Path $_ -Algorithm SHA256).Hash.ToLowerInvariant())  $(Split-Path -Leaf $_)"
        }
        Set-Content -Path $checksumsFile -Value ($lines -join "`r`n") -Encoding ASCII
    }

    Write-Host "`nDone! Standalone executables saved to: $distDir" -ForegroundColor Green
    Get-ChildItem $distDir | Select-Object Name, @{Name='SizeMB';Expression={[Math]::Round($_.Length / 1MB, 2)}}
}
finally {
    if (Test-Path $tempBuildRoot) {
        Remove-Item $tempBuildRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
