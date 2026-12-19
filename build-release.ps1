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
$tempBuildRoot = Join-Path ([System.IO.Path]::GetTempPath()) "electrowidget-publish-$([Guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Force -Path $distDir | Out-Null

try {
    Write-Host "1/2 Publishing unified ElectroWidget v2.0.0 (Kyiv City + Kyiv Region + Cherkasy, standalone win-x64)..." -ForegroundColor Cyan
    $appOut = Join-Path $tempBuildRoot 'app'
    & $dotnet publish "$PSScriptRoot\kyiv-region-widget\src\KyivElectroWidget.App\KyivElectroWidget.App.csproj" `
        -c Release `
        -r win-x64 `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:DebugType=None `
        -p:DebugSymbols=false `
        -o $appOut
    if ($LASTEXITCODE -ne 0) { throw "ElectroWidget publish failed with exit code $LASTEXITCODE" }

    # Remove legacy v1.x split executables from dist/
    foreach ($legacyName in @('KyivElectroWidget-win-x64.exe', 'CherkasyElectroWidget-win-x64.exe', 'MOlexiy-TaskbarWidget.cer')) {
        $legacyPath = Join-Path $distDir $legacyName
        if (Test-Path $legacyPath) {
            Remove-Item $legacyPath -Force -ErrorAction SilentlyContinue
        }
    }

    $outputExe = Join-Path $distDir 'ElectroWidget-win-x64.exe'
    Copy-Item (Join-Path $appOut 'ElectroWidget.exe') $outputExe -Force

    $checksumsFile = Join-Path $distDir 'SHA256SUMS.txt'
    $certFile = Join-Path $distDir 'MOlexiy-TaskbarWidget.cer'
    $hasTrustedPfx = -not [string]::IsNullOrWhiteSpace($env:CODESIGN_PFX_BASE64)

    if ($hasTrustedPfx -or $SelfSign) {
        Write-Host "2/2 Signing executable & generating SHA256SUMS.txt..." -ForegroundColor Cyan
        & "$PSScriptRoot\scripts\sign-executables.ps1" `
            -Files @($outputExe) `
            -PfxBase64 $env:CODESIGN_PFX_BASE64 `
            -PfxPassword $env:CODESIGN_PFX_PASSWORD `
            -ExportCertPath $(if ($SelfSign) { $certFile } else { '' }) `
            -ChecksumsPath $checksumsFile
    }
    else {
        Write-Host "2/2 Generating SHA256SUMS.txt (clean PE build)..." -ForegroundColor Cyan
        $hash = (Get-FileHash -Path $outputExe -Algorithm SHA256).Hash.ToLowerInvariant()
        Set-Content -Path $checksumsFile -Value "$hash  $(Split-Path -Leaf $outputExe)" -Encoding ASCII
    }

    Write-Host "`nDone! Standalone unified executable saved to: $distDir" -ForegroundColor Green
    Get-ChildItem $distDir | Select-Object Name, @{Name='SizeMB';Expression={[Math]::Round($_.Length / 1MB, 2)}}
}
finally {
    if (Test-Path $tempBuildRoot) {
        Remove-Item $tempBuildRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
