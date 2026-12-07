using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace Toolkit.Revit.Sdk;

/// <summary>
/// Signs an assembly with an Authenticode signature and checks whether Windows trusts the certificate.
/// </summary>
/// <remarks>
/// Signing goes through <c>SignerSign</c> from <c>mssign32.dll</c> instead of the PowerShell
/// <c>Set-AuthenticodeSignature</c> cmdlet, so a machine that forbids PowerShell can still sign, and the
/// SDK needs no Windows SDK.
/// </remarks>
internal static class AuthenticodeSignature
{
    private const uint SubjectFile = 0x1;
    private const uint CertStore = 0x2;
    private const uint CertPolicyChain = 0x2;
    private const uint NoAttribute = 0x0;
    private const uint Sha256 = 0x0000800C;

    /// <summary>
    /// Signs the file in place.
    /// </summary>
    /// <param name="path">File to sign.</param>
    /// <param name="certificate">Certificate with a private key.</param>
    public static void Sign(string path, X509Certificate2 certificate)
    {
        int fileInfoSize = Marshal.SizeOf<SignerFileInfo>();
        int subjectInfoSize = Marshal.SizeOf<SignerSubjectInfo>();
        int storeInfoSize = Marshal.SizeOf<SignerCertStoreInfo>();
        int signerCertSize = Marshal.SizeOf<SignerCert>();
        int signatureInfoSize = Marshal.SizeOf<SignerSignatureInfo>();

        IntPtr fileName = Marshal.StringToHGlobalUni(path);
        IntPtr index = Marshal.AllocHGlobal(sizeof(int));
        IntPtr fileInfo = Marshal.AllocHGlobal(fileInfoSize);
        IntPtr subjectInfo = Marshal.AllocHGlobal(subjectInfoSize);
        IntPtr storeInfo = Marshal.AllocHGlobal(storeInfoSize);
        IntPtr signerCert = Marshal.AllocHGlobal(signerCertSize);
        IntPtr signatureInfo = Marshal.AllocHGlobal(signatureInfoSize);

        try
        {
            Marshal.WriteInt32(index, 0);
            Marshal.StructureToPtr(
                new SignerFileInfo { Size = (uint)fileInfoSize, FileName = fileName, File = IntPtr.Zero },
                fileInfo,
                fDeleteOld: false);
            Marshal.StructureToPtr(
                new SignerSubjectInfo
                {
                    Size = (uint)subjectInfoSize,
                    Index = index,
                    SubjectChoice = SubjectFile,
                    FileInfo = fileInfo,
                },
                subjectInfo,
                fDeleteOld: false);
            Marshal.StructureToPtr(
                new SignerCertStoreInfo
                {
                    Size = (uint)storeInfoSize,
                    SigningCertificate = certificate.Handle,
                    CertPolicy = CertPolicyChain,
                    Store = IntPtr.Zero,
                },
                storeInfo,
                fDeleteOld: false);
            Marshal.StructureToPtr(
                new SignerCert
                {
                    Size = (uint)signerCertSize,
                    CertChoice = CertStore,
                    CertStoreInfo = storeInfo,
                    Window = IntPtr.Zero,
                },
                signerCert,
                fDeleteOld: false);
            Marshal.StructureToPtr(
                new SignerSignatureInfo
                {
                    Size = (uint)signatureInfoSize,
                    HashAlgorithm = Sha256,
                    AttributeChoice = NoAttribute,
                    Attribute = IntPtr.Zero,
                    Authenticated = IntPtr.Zero,
                    Unauthenticated = IntPtr.Zero,
                },
                signatureInfo,
                fDeleteOld: false);

            int result = SignerSign(
                subjectInfo,
                signerCert,
                signatureInfo,
                IntPtr.Zero,
                IntPtr.Zero,
                IntPtr.Zero,
                IntPtr.Zero);

            if (result != 0)
                throw new InvalidOperationException($"Authenticode signing failed with 0x{result:X8}.");
        }
        finally
        {
            Marshal.FreeHGlobal(signatureInfo);
            Marshal.FreeHGlobal(signerCert);
            Marshal.FreeHGlobal(storeInfo);
            Marshal.FreeHGlobal(subjectInfo);
            Marshal.FreeHGlobal(fileInfo);
            Marshal.FreeHGlobal(index);
            Marshal.FreeHGlobal(fileName);
        }
    }

    /// <summary>
    /// Tells whether the certificate chain builds against the stores of the current user.
    /// </summary>
    /// <param name="certificate">Certificate to check.</param>
    public static bool IsTrusted(X509Certificate2 certificate)
    {
        using var chain = new X509Chain();
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        return chain.Build(certificate);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SignerFileInfo
    {
        public uint Size;
        public IntPtr FileName;
        public IntPtr File;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SignerSubjectInfo
    {
        public uint Size;
        public IntPtr Index;
        public uint SubjectChoice;
        public IntPtr FileInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SignerCert
    {
        public uint Size;
        public uint CertChoice;
        public IntPtr CertStoreInfo;
        public IntPtr Window;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SignerCertStoreInfo
    {
        public uint Size;
        public IntPtr SigningCertificate;
        public uint CertPolicy;
        public IntPtr Store;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SignerSignatureInfo
    {
        public uint Size;
        public uint HashAlgorithm;
        public uint AttributeChoice;
        public IntPtr Attribute;
        public IntPtr Authenticated;
        public IntPtr Unauthenticated;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

    [DllImport("mssign32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int SignerSign(
        IntPtr subject,
        IntPtr certificate,
        IntPtr signature,
        IntPtr providerInfo,
        IntPtr timeStampServer,
        IntPtr request,
        IntPtr sipData);
}
