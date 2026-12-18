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
    Write-Host "1/2 Publishing KyivElectroWidget (standalone single-file win-x64)..." -ForegroundColor Cyan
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

    Copy-Item (Join-Path $kyivOut 'KyivElectroWidget.exe') (Join-Path $distDir 'KyivElectroWidget-win-x64.exe') -Force

    Write-Host "2/2 Publishing CherkasyElectroWidget (standalone single-file win-x64)..." -ForegroundColor Cyan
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

    Copy-Item (Join-Path $cherkasyOut 'CherkasyElectroWidget.exe') (Join-Path $distDir 'CherkasyElectroWidget-win-x64.exe') -Force

    Write-Host "`nDone! Standalone executables saved to: $distDir" -ForegroundColor Green
    Get-ChildItem $distDir | Select-Object Name, @{Name='SizeMB';Expression={[Math]::Round($_.Length / 1MB, 1)}}
}
finally {
    if (Test-Path $tempBuildRoot) {
        Remove-Item $tempBuildRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
