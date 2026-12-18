param(
    [Parameter(Mandatory = $true)]
    [string[]]$Files,

    [string]$PfxBase64 = '',
    [string]$PfxPassword = '',
    [string]$ExportCertPath = '',
    [string]$ChecksumsPath = '',
    [string]$Subject = 'CN=MOlexiy Taskbar Widget Open Source'
)

$ErrorActionPreference = 'Stop'

function Get-OrCreateSigningCertificate {
    if (-not [string]::IsNullOrWhiteSpace($PfxBase64)) {
        Write-Host "Loading code-signing certificate from PFX secret..." -ForegroundColor Cyan
        $pfxBytes = [Convert]::FromBase64String($PfxBase64)
        $flags = [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::Exportable `
            -bor [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::PersistKeySet `
            -bor [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::UserKeySet
        return New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($pfxBytes, $PfxPassword, $flags)
    }

    $existing = Get-ChildItem -Path 'Cert:\CurrentUser\My' -CodeSigningCert -ErrorAction SilentlyContinue |
        Where-Object { $_.Subject -eq $Subject -and $_.NotAfter -gt (Get-Date).AddDays(30) } |
        Sort-Object NotAfter -Descending |
        Select-Object -First 1

    if ($null -ne $existing) {
        Write-Host "Using existing local code-signing certificate: $($existing.Thumbprint)" -ForegroundColor Cyan
        return $existing
    }

    Write-Host "Creating self-signed RSA-3072 SHA-256 code-signing certificate ($Subject)..." -ForegroundColor Cyan
    return New-SelfSignedCertificate `
        -Type CodeSigningCert `
        -Subject $Subject `
        -FriendlyName 'MOlexiy Taskbar Widget Code Signing' `
        -KeyAlgorithm RSA `
        -KeyLength 3072 `
        -HashAlgorithm SHA256 `
        -CertStoreLocation 'Cert:\CurrentUser\My' `
        -NotAfter (Get-Date).AddYears(3)
}

$cert = Get-OrCreateSigningCertificate

if (-not [string]::IsNullOrWhiteSpace($ExportCertPath)) {
    $certDir = Split-Path -Parent $ExportCertPath
    if (-not [string]::IsNullOrWhiteSpace($certDir)) {
        New-Item -ItemType Directory -Force -Path $certDir | Out-Null
    }
    Export-Certificate -Cert $cert -FilePath $ExportCertPath -Type CERT -Force | Out-Null
    Write-Host "Exported public certificate: $ExportCertPath" -ForegroundColor Gray
}

foreach ($file in $Files) {
    if (-not (Test-Path $file)) {
        throw "File not found for signing: $file"
    }

    Write-Host "Signing $(Split-Path -Leaf $file)..." -ForegroundColor Cyan
    $sig = Set-AuthenticodeSignature `
        -FilePath $file `
        -Certificate $cert `
        -HashAlgorithm SHA256 `
        -TimestampServer 'http://timestamp.digicert.com'

    if ($sig.Status -eq 'NotSigned' -or $sig.Status -eq 'UnknownError') {
        Write-Warning "Timestamped signing returned $($sig.Status); retrying without external timestamp server..."
        $sig = Set-AuthenticodeSignature `
            -FilePath $file `
            -Certificate $cert `
            -HashAlgorithm SHA256
    }

    if ($sig.Status -eq 'NotSigned' -or $sig.Status -eq 'HashMismatch') {
        throw "Failed to sign $file (Status: $($sig.Status), Message: $($sig.StatusMessage))"
    }

    Write-Host "  Signed: Status=$($sig.Status), Thumbprint=$($sig.SignerCertificate.Thumbprint)" -ForegroundColor Green
}

if (-not [string]::IsNullOrWhiteSpace($ChecksumsPath)) {
    $checksumLines = @()
    foreach ($file in $Files) {
        $hash = (Get-FileHash -Path $file -Algorithm SHA256).Hash.ToLowerInvariant()
        $name = Split-Path -Leaf $file
        $checksumLines += "$hash  $name"
    }
    if (-not [string]::IsNullOrWhiteSpace($ExportCertPath) -and (Test-Path $ExportCertPath)) {
        $certHash = (Get-FileHash -Path $ExportCertPath -Algorithm SHA256).Hash.ToLowerInvariant()
        $certName = Split-Path -Leaf $ExportCertPath
        $checksumLines += "$certHash  $certName"
    }
    Set-Content -Path $ChecksumsPath -Value ($checksumLines -join "`r`n") -Encoding ASCII
    Write-Host "Generated SHA-256 checksums: $ChecksumsPath" -ForegroundColor Green
}
