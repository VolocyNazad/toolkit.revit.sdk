<#
.SYNOPSIS
Shared certificate pieces for the development code signing scripts.

.DESCRIPTION
`Install-CodeSigningCertificate.ps1`, `Set-AddinAssemblySignature.ps1` and
`Remove-CodeSigningCertificate.ps1` work with the same subject, certificate and stores. This module
keeps them in one place, so the scripts cannot drift apart.

The scripts read and write the stores through
`System.Security.Cryptography.X509Certificates.X509Store` instead of the `Cert:` provider. A machine
where PowerShell cannot load that provider then still finds the certificate, and a build without one
stays unsigned instead of failing.
#>

$DevelopmentCodeSigningSubject = 'CN=Revit Add-in Development'

$DevelopmentCertificateStoreNames = @('My', 'Root', 'TrustedPublisher')

$DevelopmentTrustStoreNames = @('Root', 'TrustedPublisher')

$CodeSigningUsageOid = '1.3.6.1.5.5.7.3.3'

# A Windows PowerShell process started from PowerShell 7 inherits that installation's module path, and
# then resolves modules to the PowerShell 7 copies, which fail here: the certificate provider, the PKI
# module and Set-AuthenticodeSignature disappear. Keep only the in-box module directories of this
# PowerShell, which is all the scripts use, so the right module versions always win.
$env:PSModulePath = @(
    (Join-Path $PSHOME 'Modules'),
    (Join-Path $env:ProgramFiles 'WindowsPowerShell\Modules'),
    (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'WindowsPowerShell\Modules')
) -join ';'

function Open-DevelopmentCertificateStore {
    <#
    .SYNOPSIS
    Opens one of the current user's certificate stores and returns it.

    .DESCRIPTION
    The caller closes the store. An open store needs no `Cert:` provider, whose absence on a
    locked-down machine must not fail the scripts.

    .PARAMETER Name
    Store name, such as `My`, `Root` or `TrustedPublisher`.

    .PARAMETER Flags
    Access mode: `ReadOnly` for lookups, `ReadWrite` for install and removal.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Name,

        [Parameter(Mandatory)][System.Security.Cryptography.X509Certificates.OpenFlags]$Flags
    )

    $store = [System.Security.Cryptography.X509Certificates.X509Store]::new(
        $Name,
        [System.Security.Cryptography.X509Certificates.StoreLocation]::CurrentUser)

    $store.Open($Flags)
    return $store
}

function Test-CodeSigningUsage {
    <#
    .SYNOPSIS
    Tells whether a certificate carries the code signing extended key usage.

    .PARAMETER Certificate
    Certificate to inspect.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][System.Security.Cryptography.X509Certificates.X509Certificate2]$Certificate
    )

    $extension = $Certificate.Extensions |
        Where-Object { $_ -is [System.Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension] } |
        Select-Object -First 1

    if (-not $extension) {
        return $false
    }

    return @($extension.EnhancedKeyUsages | ForEach-Object { $_.Value }) -contains $CodeSigningUsageOid
}

function Get-DevelopmentCodeSigningCertificate {
    <#
    .SYNOPSIS
    Finds the development code signing certificate in the current user's personal store.

    .PARAMETER Subject
    Certificate subject to match. Defaults to the development subject.

    .PARAMETER Thumbprint
    Returns this certificate instead of searching by subject, or `$null` when the store has no such
    certificate.

    .PARAMETER MinimumRemainingDays
    Rejects certificates that expire sooner. The install script passes 30, so it replaces a
    certificate before the certificate becomes unusable.
    #>
    [CmdletBinding()]
    param(
        [string]$Subject = $DevelopmentCodeSigningSubject,

        [string]$Thumbprint,

        [int]$MinimumRemainingDays = 0
    )

    $store = Open-DevelopmentCertificateStore `
        -Name 'My' `
        -Flags ([System.Security.Cryptography.X509Certificates.OpenFlags]::ReadOnly)

    try {
        $certificates = @($store.Certificates)

        if ($Thumbprint) {
            return $certificates |
                Where-Object { $_.Thumbprint -eq $Thumbprint } |
                Select-Object -First 1
        }

        $notAfter = (Get-Date).AddDays($MinimumRemainingDays)

        return $certificates |
            Where-Object {
                $_.Subject -eq $Subject -and
                $_.HasPrivateKey -and
                $_.NotAfter -gt $notAfter -and
                (Test-CodeSigningUsage -Certificate $_)
            } |
            Sort-Object NotAfter -Descending |
            Select-Object -First 1
    } finally {
        $store.Close()
    }
}

Export-ModuleMember -Function Get-DevelopmentCodeSigningCertificate, Open-DevelopmentCertificateStore `
    -Variable DevelopmentCodeSigningSubject, DevelopmentCertificateStoreNames, DevelopmentTrustStoreNames
