using System.Diagnostics;
using Xunit;

namespace Toolkit.Revit.Sdk.Tests;

/// <summary>
/// Tests for the <c>SignAddinAssembly</c> target: in a Debug configuration it signs the output assembly
/// with a development code signing certificate, so Revit stops asking for permission to load the
/// add-in on every start. A Release configuration stays unsigned even when the flag is on.
/// </summary>
public sealed class SignAddinAssemblyTests
{
    /// <summary>The subject the targets file assigns when the project sets none.</summary>
    private const string DefaultSubject = "CN=Revit Add-in Development";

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

            var status = RunPowerShell(
                $"$signature = Get-AuthenticodeSignature -LiteralPath '{targetPath}'; $signature.Status");
            Assert.Equal("NotSigned", status.Trim());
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
            Assert.Contains(errors, error => error.Contains("exit code 1", StringComparison.Ordinal));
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

            var status = RunPowerShell(
                $"$signature = Get-AuthenticodeSignature -LiteralPath '{targetPath}'; $signature.Status");
            Assert.Equal("NotSigned", status.Trim());
        }
        finally
        {
            File.Delete(targetPath);
        }
    }

    [Fact]
    public void Build_CertificateInTheStore_SignsTheAssembly()
    {
        var subject = UniqueSubject();
        var thumbprint = CreateCertificate(subject);
        var targetPath = CopyTestAssembly();
        try
        {
            var (success, errors, warnings) =
                RunSignTarget(targetPath, enabled: true, subject: subject, thumbprint: thumbprint);

            Assert.True(success, string.Join(Environment.NewLine, errors));
            Assert.Empty(errors);
            Assert.Contains(warnings, warning => warning.Contains("InstallCodeSigningCertificate", StringComparison.Ordinal));

            var signature = RunPowerShell(
                $"$signature = Get-AuthenticodeSignature -LiteralPath '{targetPath}'; "
                + "$signature.Status; $signature.SignerCertificate.Thumbprint");
            var lines = signature.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            Assert.Equal(thumbprint.ToUpperInvariant(), lines[1].ToUpperInvariant());
        }
        finally
        {
            File.Delete(targetPath);
            RemoveCertificate(thumbprint);
        }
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
                <SignAddinAssembly>{(enabled ? "true" : "false")}</SignAddinAssembly>
                <CodeSigningCertificateSubject>{subject ?? DefaultSubject}</CodeSigningCertificateSubject>
                <CodeSigningCertificateThumbprint>{thumbprint}</CodeSigningCertificateThumbprint>
              </PropertyGroup>
              <Import Project="{SdkPaths.File("RevitVersionResolution.props")}" />
              <Import Project="{SdkPaths.File("SignAddinAssembly.targets")}" />
            </Project>
            """;

        var projectInstance = TestProjectFactory.CreateProjectInstance(xml);
        var logger = new InMemoryLogger();

        var success = projectInstance.Build(["SignAddinAssembly"], [logger]);

        return (success, logger.Errors, logger.Warnings);
    }

    /// <summary>
    /// Creates a subject nobody else uses, so the search cannot find a certificate on the machine
    /// that runs the tests.
    /// </summary>
    private static string UniqueSubject() => $"CN=Toolkit Revit Sdk Test {Guid.NewGuid():N}";

    private static string TempPath(string name) =>
        Path.Combine(Path.GetTempPath(), $"toolkit-revit-sdk-{name}-{Guid.NewGuid():N}.dll");

    private static string CopyTestAssembly()
    {
        var targetPath = TempPath("signing");
        File.Copy(typeof(SignAddinAssemblyTests).Assembly.Location, targetPath);
        return targetPath;
    }

    /// <summary>
    /// Creates a code signing certificate with a private key in the current user's personal store and
    /// returns its thumbprint. The test removes the certificate in a <c>finally</c> block.
    /// </summary>
    private static string CreateCertificate(string subject)
    {
        var output = RunPowerShell(
            $"New-SelfSignedCertificate -Type CodeSigningCert -Subject '{subject}' "
            + "-KeyUsage DigitalSignature -KeyExportPolicy NonExportable "
            + "-NotAfter (Get-Date).AddDays(1) -CertStoreLocation Cert:\\CurrentUser\\My "
            + "| Select-Object -ExpandProperty Thumbprint");

        return output.Trim();
    }

    private static void RemoveCertificate(string thumbprint) =>
        RunPowerShell($"Remove-Item -LiteralPath 'Cert:\\CurrentUser\\My\\{thumbprint}' -Force");

    private static string RunPowerShell(string command)
    {
        var startInfo = new ProcessStartInfo(
            "powershell.exe",
            $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"{command}\"")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("powershell.exe could not be started.");

        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();

        if (!process.WaitForExit(120_000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"powershell.exe did not finish in time: {command}");
        }

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"powershell.exe failed with exit code {process.ExitCode}: {error}");

        return output;
    }
}
