<#
.SYNOPSIS
Removes the development code signing certificate from the current user's certificate stores.

.DESCRIPTION
`Install-CodeSigningCertificate.ps1` adds the certificate to the personal store with its private key
and trusts it in the trusted root and trusted publisher stores. This script undoes that: the next build
leaves the add-in unsigned, and Revit asks for permission to load it again.

The `RemoveCodeSigningCertificate` target runs this script, so the command is
`dotnet msbuild -t:RemoveCodeSigningCertificate` in the add-in project.

The script is idempotent: when no matching certificate exists it prints a message and exits.

.PARAMETER Subject
Subject of the certificates to remove. Defaults to the development subject from
`CodeSigningCertificate.psm1`.

.PARAMETER Thumbprint
Removes only this certificate instead of every certificate with the subject.
#>
param(
    [string]$Subject,

    [string]$Thumbprint
)

$ErrorActionPreference = 'Stop'

Import-Module (Join-Path $PSScriptRoot 'CodeSigningCertificate.psm1') -Force

if (-not $Subject) {
    $Subject = $DevelopmentCodeSigningSubject
}

$thumbprints = @(foreach ($storeName in $DevelopmentCertificateStoreNames) {
    $store = Open-DevelopmentCertificateStore `
        -Name $storeName `
        -Flags ([System.Security.Cryptography.X509Certificates.OpenFlags]::ReadOnly)

    try {
        @($store.Certificates) |
            Where-Object {
                if ($Thumbprint) {
                    $_.Thumbprint -eq $Thumbprint
                } else {
                    $_.Subject -eq $Subject
                }
            } |
            Select-Object -ExpandProperty Thumbprint
    } finally {
        $store.Close()
    }
}) | Sort-Object -Unique

if ($thumbprints.Count -eq 0) {
    Write-Host "No certificate ($Subject) was found in the current user's stores."
    return
}

foreach ($storeName in $DevelopmentCertificateStoreNames) {
    $store = Open-DevelopmentCertificateStore `
        -Name $storeName `
        -Flags ([System.Security.Cryptography.X509Certificates.OpenFlags]::ReadWrite)

    try {
        foreach ($certificate in @($store.Certificates | Where-Object { $thumbprints -contains $_.Thumbprint })) {
            $store.Remove($certificate)
            Write-Host "Removed $($certificate.Thumbprint) from the current user's $storeName store."
        }
    } finally {
        $store.Close()
    }
}
