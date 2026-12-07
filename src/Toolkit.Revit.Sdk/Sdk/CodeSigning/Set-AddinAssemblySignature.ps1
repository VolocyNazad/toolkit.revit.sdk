<#
.SYNOPSIS
Signs the add-in assembly with the development code signing certificate.

.DESCRIPTION
The `SignAddinAssembly` target runs this script after ILRepack has produced the final assembly. Revit
then sees a signature from a trusted publisher and loads the add-in without the security prompt,
including after a rebuild.

The script reports three outcomes through its exit code. Zero means the assembly is signed and Windows
trusts the certificate. Two means there is no certificate with the requested subject: the assembly stays
unsigned, and the target reports a warning, so CI and a fresh machine still build. Three means the
assembly is signed but the certificate chain is not trusted, so Revit still asks; the target reports the
missing trust step. A thumbprint the store does not hold exits with code 1: an explicit thumbprint names
one certificate, and the build must not replace it silently.

.PARAMETER Path
Assembly to sign.

.PARAMETER Subject
Subject used to find the certificate when Thumbprint is omitted. Defaults to the development subject
from `CodeSigningCertificate.psm1`.

.PARAMETER Thumbprint
Certificate thumbprint. When set, only this certificate signs the assembly.
#>
param(
    [Parameter(Mandatory)][string]$Path,

    [string]$Subject,

    [string]$Thumbprint
)

$ErrorActionPreference = 'Stop'

Import-Module (Join-Path $PSScriptRoot 'CodeSigningCertificate.psm1') -Force

# The signing cmdlet lives in the Security module. Ask for it explicitly, so a module path that hides
# the module cannot turn a missing certificate into a failed build.
if (-not (Get-Command Set-AuthenticodeSignature -ErrorAction SilentlyContinue)) {
    Import-Module 'Microsoft.PowerShell.Security' -ErrorAction Stop
}

if (-not $Subject) {
    $Subject = $DevelopmentCodeSigningSubject
}

if (-not (Test-Path -LiteralPath $Path)) {
    throw "Assembly not found: $Path"
}

$certificate = Get-DevelopmentCodeSigningCertificate -Subject $Subject -Thumbprint $Thumbprint

if (-not $certificate) {
    if ($Thumbprint) {
        Write-Host "No certificate with thumbprint $Thumbprint in the current user's personal store."
        exit 1
    }

    Write-Host "No code signing certificate ($Subject). The assembly stays unsigned."
    exit 2
}

$signature = Set-AuthenticodeSignature -FilePath $Path -Certificate $certificate -HashAlgorithm SHA256

if ($signature.Status -ne 'Valid') {
    Write-Host "Signed $(Split-Path -Leaf $Path) with $($certificate.Thumbprint), but Windows does not trust the certificate: $($signature.Status). $($signature.StatusMessage)"
    exit 3
}

Write-Host "Signed $(Split-Path -Leaf $Path) with $($certificate.Thumbprint)."
