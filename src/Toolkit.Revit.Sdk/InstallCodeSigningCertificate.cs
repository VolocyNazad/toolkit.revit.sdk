using System.Security.Cryptography.X509Certificates;
using Microsoft.Build.Framework;
using Task = Microsoft.Build.Utilities.Task;

namespace Toolkit.Revit.Sdk;

/// <summary>
/// Creates and trusts a development code signing certificate in the current user's certificate stores.
/// </summary>
/// <remarks>
/// The certificate lives in the stores; no repository file holds the private key, and each machine
/// creates its own. The task is idempotent: it reuses a certificate with the same subject and keeps
/// every trust entry it already finds.
/// </remarks>
public sealed class InstallCodeSigningCertificate : Task
{
    /// <summary>
    /// Gets or sets the certificate subject.
    /// </summary>
    public string Subject { get; set; } = DevelopmentCertificate.DefaultSubject;

    /// <summary>
    /// Gets or sets the lifetime of a newly created certificate in years.
    /// </summary>
    public int ValidityYears { get; set; } = 10;

    /// <inheritdoc/>
    public override bool Execute()
    {
        (X509Certificate2 certificate, bool created) = DevelopmentCertificate.Install(Subject, ValidityYears);

        Log.LogMessage(
            MessageImportance.High,
            created
                ? $"Created the code signing certificate {certificate.Thumbprint}."
                : $"The code signing certificate {certificate.Thumbprint} is already installed.");
        Log.LogMessage(MessageImportance.High, $"Thumbprint: {certificate.Thumbprint}");

        return true;
    }
}
