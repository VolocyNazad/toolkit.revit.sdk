using Microsoft.Build.Framework;
using Task = Microsoft.Build.Utilities.Task;

namespace Toolkit.Revit.Sdk;

/// <summary>
/// Removes the development code signing certificate from the current user's certificate stores.
/// </summary>
/// <remarks>
/// The script that this task replaces removed the certificate from the personal, trusted root and
/// trusted publisher stores; the next build then leaves the add-in unsigned. The task is idempotent.
/// </remarks>
public sealed class RemoveCodeSigningCertificate : Task
{
    /// <summary>
    /// Gets or sets the certificate subject.
    /// </summary>
    public string Subject { get; set; } = DevelopmentCertificate.DefaultSubject;

    /// <summary>
    /// Gets or sets the certificate thumbprint. When set, only this certificate is removed.
    /// </summary>
    public string Thumbprint { get; set; } = string.Empty;

    /// <inheritdoc/>
    public override bool Execute()
    {
        int removed = DevelopmentCertificate.Remove(Subject, Thumbprint);

        Log.LogMessage(
            MessageImportance.High,
            removed == 0
                ? $"No certificate ({Subject}) was found in the current user's stores."
                : $"Removed {removed} store entries of the certificate ({Subject}).");

        return true;
    }
}
