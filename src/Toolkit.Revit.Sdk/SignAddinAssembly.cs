using System.Security.Cryptography.X509Certificates;
using Microsoft.Build.Framework;
using Task = Microsoft.Build.Utilities.Task;

namespace Toolkit.Revit.Sdk;

/// <summary>
/// Signs the add-in assembly with the development code signing certificate.
/// </summary>
/// <remarks>
/// A missing certificate is a warning, so CI and a fresh machine build without setup. A thumbprint the
/// store does not hold is an error: an explicit thumbprint names one certificate. A signed assembly
/// whose certificate chain is not trusted yet is a warning too, because Revit still asks for permission.
/// </remarks>
public sealed class SignAddinAssembly : Task
{
    /// <summary>
    /// Gets or sets the assembly to sign.
    /// </summary>
    [Required]
    public string Assembly { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the certificate subject.
    /// </summary>
    public string Subject { get; set; } = DevelopmentCertificate.DefaultSubject;

    /// <summary>
    /// Gets or sets the certificate thumbprint. When set, only this certificate signs the assembly.
    /// </summary>
    public string Thumbprint { get; set; } = string.Empty;

    /// <inheritdoc/>
    public override bool Execute()
    {
        X509Certificate2? certificate = DevelopmentCertificate.Find(Subject, Thumbprint);

        if (certificate is null)
        {
            if (!string.IsNullOrEmpty(Thumbprint))
            {
                Log.LogError($"No code signing certificate with thumbprint {Thumbprint} is installed for the current user.");
                return false;
            }

            Log.LogWarning(
                $"No code signing certificate '{Subject}' is installed for the current user, so {Assembly} stays unsigned and Revit asks for permission to load the add-in at every start. Run 'dotnet msbuild -t:InstallCodeSigningCertificate' once on this machine, or remove SignAddinAssembly from the project.");
            return true;
        }

        AuthenticodeSignature.Sign(Assembly, certificate);

        if (AuthenticodeSignature.IsTrusted(certificate))
            Log.LogMessage(MessageImportance.High, $"Signed {Path.GetFileName(Assembly)} with {certificate.Thumbprint}.");
        else
            Log.LogWarning(
                $"{Assembly} is signed with the certificate '{Subject}', but Windows does not trust its chain, so Revit still asks for permission to load the add-in. Run 'dotnet msbuild -t:InstallCodeSigningCertificate' once on this machine to trust the certificate.");

        return true;
    }
}
