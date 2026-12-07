using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Xunit;

namespace Toolkit.Revit.Sdk.Tests;

/// <summary>
/// Tests for the <c>SignAddinAssembly</c> target: in a Debug configuration it signs the output assembly
/// with a development code signing certificate, so Revit stops asking for permission to load the
/// add-in on every start. A Release configuration stays unsigned even when the flag is on.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class SignAddinAssemblyTests
{
    /// <summary>The subject the targets file assigns when the project sets none.</summary>
    private const string DefaultSubject = "CN=Revit Add-in Development";

    /// <summary>The extended key usage that marks a certificate for code signing.</summary>
    private const string CodeSigningUsageOid = "1.3.6.1.5.5.7.3.3";

    [Fact]
    public void Evaluate_SigningIsOffByDefault()
    {
        var project = TestProjectFactory.CreateEvaluatedProject($"""
            <Project>
              <Import Project="{SdkPaths.File("SignAddinAssembly.targets")}" />
            </Project>
            """);

        Assert.Equal("false", project.GetPropertyValue("SignAddinAssembly"));
        Assert.Equal(DefaultSubject, project.GetPropertyValue("CodeSigningCertificateSubject"));
    }

    [Fact]
    public void Build_SigningIsOff_DoesNotTouchTheAssembly()
    {
        var targetPath = TempPath("unsigned");

        var (success, errors, warnings) = RunSignTarget(targetPath, enabled: false);

        Assert.True(success);
        Assert.Empty(errors);
        Assert.Empty(warnings);
        Assert.False(File.Exists(targetPath));
    }

    [Fact]
    public void Build_NoCertificateForSubject_WarnsAndLeavesTheAssemblyUnsigned()
    {
        var targetPath = CopyTestAssembly();
        try
        {
            var (success, errors, warnings) = RunSignTarget(targetPath, enabled: true, subject: UniqueSubject());

            Assert.True(success, string.Join(Environment.NewLine, errors));
            Assert.Empty(errors);
            Assert.Contains(warnings, warning => warning.Contains("InstallCodeSigningCertificate", StringComparison.Ordinal));
            Assert.Null(ReadSignerThumbprint(targetPath));
        }
        finally
        {
            File.Delete(targetPath);
        }
    }

    [Fact]
    public void Build_ThumbprintIsNotInTheStore_Fails()
    {
        var targetPath = CopyTestAssembly();
        try
        {
            var (success, errors, _) = RunSignTarget(targetPath, enabled: true, thumbprint: new string('0', 40));

            Assert.False(success);
            Assert.Contains(errors, error => error.Contains("thumbprint", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            File.Delete(targetPath);
        }
    }

    [Fact]
    public void Build_ReleaseConfiguration_DoesNotSignEvenWhenEnabled()
    {
        var targetPath = CopyTestAssembly();
        try
        {
            var (success, errors, warnings) = RunSignTarget(
                targetPath,
                enabled: true,
                configuration: "Release_2026",
                subject: UniqueSubject());

            Assert.True(success, string.Join(Environment.NewLine, errors));
            Assert.Empty(errors);
            Assert.Empty(warnings);
            Assert.Null(ReadSignerThumbprint(targetPath));
        }
        finally
        {
            File.Delete(targetPath);
        }
    }

    [Fact]
    public void Build_CertificateInTheStore_SignsTheAssembly()
    {
        using var certificate = TestCertificate.Create(UniqueSubject());
        var targetPath = CopyTestAssembly();
        try
        {
            var (success, errors, warnings) = RunSignTarget(
                targetPath,
                enabled: true,
                subject: certificate.Subject,
                thumbprint: certificate.Thumbprint);

            Assert.True(success, string.Join(Environment.NewLine, errors));
            Assert.Empty(errors);
            Assert.Contains(warnings, warning => warning.Contains("InstallCodeSigningCertificate", StringComparison.Ordinal));
            Assert.Equal(certificate.Thumbprint, ReadSignerThumbprint(targetPath));
        }
        finally
        {
            File.Delete(targetPath);
        }
    }

    [Fact]
    public void InstallAndRemove_CreateAndRemoveTheCertificate()
    {
        // Adding the certificate to the trusted root store asks the user to confirm the publisher. A
        // hosted runner has no desktop to answer the question and blocks forever, so CI skips this test;
        // the smoke run on a developer machine installs the certificate for real.
        Assert.SkipWhen(IsContinuousIntegration(), "The root trust step needs a person to confirm the certificate.");

        var subject = UniqueSubject();
        var xml = $"""
            <Project>
              <PropertyGroup>
                <BuildTasksAssembly>{typeof(Toolkit.Revit.Sdk.SignAddinAssembly).Assembly.Location}</BuildTasksAssembly>
                <CodeSigningCertificateSubject>{subject}</CodeSigningCertificateSubject>
              </PropertyGroup>
              <Import Project="{SdkPaths.File("SignAddinAssembly.targets")}" />
            </Project>
            """;

        var install = RunTarget(xml, ["InstallCodeSigningCertificate"]);
        try
        {
            Assert.True(install.Success, string.Join(Environment.NewLine, install.Errors));
            Assert.Empty(install.Errors);

            List<X509Certificate2> personal = FindCertificates(StoreName.My, subject);
            Assert.Single(personal);
            Assert.True(personal[0].HasPrivateKey);
            Assert.Single(FindCertificates(StoreName.Root, subject));
            Assert.Single(FindCertificates(StoreName.TrustedPublisher, subject));
        }
        finally
        {
            var remove = RunTarget(xml, ["RemoveCodeSigningCertificate"]);
            Assert.True(remove.Success, string.Join(Environment.NewLine, remove.Errors));
        }

        Assert.Empty(FindCertificates(StoreName.My, subject));
    }

    private static (bool Success, List<string> Errors, List<string> Warnings) RunSignTarget(
        string targetPath,
        bool enabled,
        string configuration = "Debug_2026",
        string? subject = null,
        string? thumbprint = null)
    {
        var xml = $"""
            <Project>
              <PropertyGroup>
                <Configuration>{configuration}</Configuration>
                <TargetPath>{targetPath}</TargetPath>
                <BuildTasksAssembly>{typeof(Toolkit.Revit.Sdk.SignAddinAssembly).Assembly.Location}</BuildTasksAssembly>
                <SignAddinAssembly>{(enabled ? "true" : "false")}</SignAddinAssembly>
                <CodeSigningCertificateSubject>{subject ?? DefaultSubject}</CodeSigningCertificateSubject>
                <CodeSigningCertificateThumbprint>{thumbprint}</CodeSigningCertificateThumbprint>
              </PropertyGroup>
              <Import Project="{SdkPaths.File("RevitVersionResolution.props")}" />
              <Import Project="{SdkPaths.File("SignAddinAssembly.targets")}" />
            </Project>
            """;

        return RunTarget(xml, ["SignAddinAssembly"]);
    }

    private static (bool Success, List<string> Errors, List<string> Warnings) RunTarget(
        string projectXml,
        string[] targets)
    {
        var projectInstance = TestProjectFactory.CreateProjectInstance(projectXml);
        var logger = new InMemoryLogger();

        var success = projectInstance.Build(targets, [logger]);

        return (success, logger.Errors, logger.Warnings);
    }

    private static List<X509Certificate2> FindCertificates(StoreName storeName, string subject)
    {
        using var store = new X509Store(storeName, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadOnly);

        return store.Certificates
            .Cast<X509Certificate2>()
            .Where(certificate => certificate.Subject == subject)
            .ToList();
    }

    /// <summary>
    /// Returns the thumbprint of the certificate that signed the file, or <c>null</c> when the file
    /// carries no Authenticode signature.
    /// </summary>
    private static string? ReadSignerThumbprint(string path)
    {
        try
        {
#pragma warning disable SYSLIB0057 // X509CertificateLoader cannot read the signer of an Authenticode signature.
            using var certificate = X509Certificate.CreateFromSignedFile(path);
#pragma warning restore SYSLIB0057
            return certificate.GetCertHashString();
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    /// <summary>
    /// Creates a subject nobody else uses, so the search cannot find a certificate on the machine
    /// that runs the tests.
    /// </summary>
    private static string UniqueSubject() => $"CN=Toolkit Revit Sdk Test {Guid.NewGuid():N}";

    /// <summary>
    /// Tells whether the tests run on a continuous integration agent, which has no desktop to confirm
    /// the trusted root certificate.
    /// </summary>
    private static bool IsContinuousIntegration() =>
        string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase);

    private static string TempPath(string name) =>
        Path.Combine(Path.GetTempPath(), $"toolkit-revit-sdk-{name}-{Guid.NewGuid():N}.dll");

    private static string CopyTestAssembly()
    {
        var targetPath = TempPath("signing");
        File.Copy(typeof(SignAddinAssemblyTests).Assembly.Location, targetPath);
        return targetPath;
    }

    /// <summary>
    /// A code signing certificate with a private key in the current user's personal store. The test
    /// removes the certificate and its key when it disposes the instance.
    /// </summary>
    private sealed class TestCertificate : IDisposable
    {
        private readonly string _keyName;

        private TestCertificate(string subject, string keyName, X509Certificate2 certificate)
        {
            Subject = subject;
            _keyName = keyName;
            Certificate = certificate;
        }

        public string Subject { get; }

        public string Thumbprint => Certificate.Thumbprint;

        private X509Certificate2 Certificate { get; }

        public static TestCertificate Create(string subject)
        {
            var keyName = $"toolkit-revit-sdk-test-{Guid.NewGuid():N}";

            using var key = CngKey.Create(
                CngAlgorithm.Rsa,
                keyName,
                new CngKeyCreationParameters
                {
                    Provider = CngProvider.MicrosoftSoftwareKeyStorageProvider,
                    KeyUsage = CngKeyUsages.Signing,
                    ExportPolicy = CngExportPolicies.None,
                });

            using var rsa = new RSACng(key);
            var request = new CertificateRequest(subject, rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, critical: false));
            request.CertificateExtensions.Add(
                new X509EnhancedKeyUsageExtension(new OidCollection { new(CodeSigningUsageOid) }, critical: false));

            using var created = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

            using var store = OpenStore(OpenFlags.ReadWrite);
            store.Add(created);
            var stored = store.Certificates.Find(X509FindType.FindByThumbprint, created.Thumbprint, false)[0];

            return new TestCertificate(subject, keyName, stored);
        }

        public void Dispose()
        {
            using (var store = OpenStore(OpenFlags.ReadWrite))
            {
                store.Remove(Certificate);
            }

            using var key = CngKey.Open(_keyName, CngProvider.MicrosoftSoftwareKeyStorageProvider);
            key.Delete();
            Certificate.Dispose();
        }

        private static X509Store OpenStore(OpenFlags flags)
        {
            var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
            store.Open(flags);
            return store;
        }
    }
}
