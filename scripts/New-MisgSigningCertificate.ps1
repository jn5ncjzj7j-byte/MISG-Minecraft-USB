param(
    [string]$OutputDirectory = (Join-Path $env:USERPROFILE "MISG-CodeSigning")
)

$ErrorActionPreference = "Stop"

New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null

$certificateParameters = @{
    Subject = "CN=MISG Minecraft Server USB"
    Type = "CodeSigningCert"
    CertStoreLocation = "Cert:\CurrentUser\My"
    KeyAlgorithm = "RSA"
    KeyLength = 3072
    HashAlgorithm = "SHA256"
    KeyExportPolicy = "Exportable"
    NotAfter = (Get-Date).AddYears(3)
}

$certificate = New-SelfSignedCertificate @certificateParameters
$password = Read-Host "Create a strong password for the private certificate file" -AsSecureString
$pfxPath = Join-Path $OutputDirectory "MISG-CodeSigning.pfx"
$cerPath = Join-Path $OutputDirectory "MISG-CodeSigning.cer"

Export-PfxCertificate -Cert $certificate -FilePath $pfxPath -Password $password | Out-Null
Export-Certificate -Cert $certificate -FilePath $cerPath | Out-Null

Write-Host ""
Write-Host "Certificate created."
Write-Host "Private file: $pfxPath"
Write-Host "Public file:  $cerPath"
Write-Host "Thumbprint:   $($certificate.Thumbprint)"
Write-Host ""
Write-Host "Keep the PFX private. Never upload it to the repository or a public release."
Write-Host "The CER contains only the public certificate."