using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Toolkit.Revit.Sdk;

/// <summary>
/// Finds, creates and removes the development code signing certificate in the current user's stores.
/// </summary>
/// <remarks>
/// The certificate is created with CryptoAPI instead of PowerShell, so a machine where the execution
/// policy or AppLocker blocks PowerShell can still install the certificate.
/// </remarks>
internal static class DevelopmentCertificate
{
    /// <summary>
    /// The subject used when a project sets none.
    /// </summary>
    internal const string DefaultSubject = "CN=Revit Add-in Development";

    private const string ProviderName = "Microsoft Enhanced RSA and AES Cryptographic Provider";
    private const uint ProviderTypeRsaAes = 24;
    private const uint NewKeySet = 0x8;
    private const uint AtSignature = 2;
    private const int KeySize = 2048;
    private const string CodeSigningUsageOid = "1.3.6.1.5.5.7.3.3";

    private static readonly string[] CertificateStoreNames = ["My", "Root", "TrustedPublisher"];
    private static readonly string[] TrustStoreNames = ["Root", "TrustedPublisher"];

    /// <summary>
    /// Finds a certificate with a private key: by thumbprint when one is given, otherwise by subject.
    /// </summary>
    /// <param name="subject">Certificate subject.</param>
    /// <param name="thumbprint">Thumbprint that names exactly one certificate, or an empty string.</param>
    public static X509Certificate2? Find(string subject, string? thumbprint)
    {
        using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadOnly);

        foreach (X509Certificate2 certificate in store.Certificates)
        {
            if (!certificate.HasPrivateKey)
                continue;

            bool matches = string.IsNullOrEmpty(thumbprint)
                ? string.Equals(certificate.Subject, subject, StringComparison.OrdinalIgnoreCase)
                : string.Equals(certificate.Thumbprint, thumbprint, StringComparison.OrdinalIgnoreCase);

            if (matches)
                return certificate;
        }

        return null;
    }

    /// <summary>
    /// Creates the certificate when no usable one exists and trusts it in the current user's stores.
    /// </summary>
    /// <param name="subject">Certificate subject.</param>
    /// <param name="validityYears">Lifetime of a newly created certificate in years.</param>
    /// <returns>The certificate and whether this call created it.</returns>
    public static (X509Certificate2 Certificate, bool Created) Install(string subject, int validityYears)
    {
        X509Certificate2? existing = Find(subject, thumbprint: null);
        bool created = existing is null || existing.NotAfter <= DateTime.Now.AddDays(30);
        X509Certificate2 certificate = created ? Create(subject, validityYears) : existing!;

        if (created)
            Add(certificate, StoreName.My);

        foreach (string storeName in TrustStoreNames)
            Add(certificate, ParseStoreName(storeName));

        return (certificate, created);
    }

    /// <summary>
    /// Removes the matching certificates from the current user's personal, trusted root and trusted
    /// publisher stores.
    /// </summary>
    /// <param name="subject">Certificate subject.</param>
    /// <param name="thumbprint">Thumbprint that names exactly one certificate, or an empty string.</param>
    /// <returns>The number of store entries removed.</returns>
    public static int Remove(string subject, string? thumbprint)
    {
        int removed = 0;

        foreach (string storeName in CertificateStoreNames)
        {
            using var store = new X509Store(ParseStoreName(storeName), StoreLocation.CurrentUser);
            store.Open(OpenFlags.ReadWrite);

            X509Certificate2Collection matches = FindMatches(store, subject, thumbprint);
            store.RemoveRange(matches);
            removed += matches.Count;
        }

        return removed;
    }

    private static X509Certificate2Collection FindMatches(X509Store store, string subject, string? thumbprint)
    {
        var matches = new X509Certificate2Collection();

        foreach (X509Certificate2 certificate in store.Certificates)
        {
            bool matchesEntry = string.IsNullOrEmpty(thumbprint)
                ? string.Equals(certificate.Subject, subject, StringComparison.OrdinalIgnoreCase)
                : string.Equals(certificate.Thumbprint, thumbprint, StringComparison.OrdinalIgnoreCase);

            if (matchesEntry)
                matches.Add(certificate);
        }

        return matches;
    }

    private static StoreName ParseStoreName(string name) => name switch
    {
        "My" => StoreName.My,
        "Root" => StoreName.Root,
        "TrustedPublisher" => StoreName.TrustedPublisher,
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown certificate store."),
    };

    private static bool Contains(X509Store store, X509Certificate2 certificate) =>
        store.Certificates.Find(X509FindType.FindByThumbprint, certificate.Thumbprint, validOnly: false).Count > 0;

    private static void Add(X509Certificate2 certificate, StoreName storeName)
    {
        using var store = new X509Store(storeName, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadWrite);

        if (Contains(store, certificate))
            return;

        store.Add(certificate);
    }

    private static X509Certificate2 Create(string subject, int validityYears)
    {
        string containerName = "VolocyNazad.Revit.Add-in." + Guid.NewGuid().ToString("N");

        if (!CryptAcquireContextW(out IntPtr provider, containerName, ProviderName, ProviderTypeRsaAes, NewKeySet))
            throw new Win32Exception(Marshal.GetLastWin32Error());

        try
        {
            if (!CryptGenKey(provider, AtSignature, (uint)KeySize << 16, out IntPtr key))
                throw new Win32Exception(Marshal.GetLastWin32Error());

            try
            {
                return CreateCertificate(provider, containerName, subject, validityYears);
            }
            finally
            {
                CryptDestroyKey(key);
            }
        }
        finally
        {
            CryptReleaseContext(provider, 0);
        }
    }

    private static X509Certificate2 CreateCertificate(
        IntPtr provider,
        string containerName,
        string subject,
        int validityYears)
    {
        byte[] name = new X500DistinguishedName(subject).RawData;
        var allocations = new List<IntPtr>();
        var subjectBlob = new CryptoApiBlob
        {
            cbData = name.Length,
            pbData = Marshal.AllocHGlobal(name.Length),
        };
        allocations.Add(subjectBlob.pbData);
        Marshal.Copy(name, 0, subjectBlob.pbData, name.Length);

        try
        {
            var keyProvInfo = new CryptKeyProvInfo
            {
                ContainerName = containerName,
                ProviderName = ProviderName,
                ProviderType = ProviderTypeRsaAes,
                Flags = 0,
                ParameterCount = 0,
                Parameters = IntPtr.Zero,
                KeySpec = AtSignature,
            };
            var startTime = SystemTime.FromDateTime(DateTime.Now.AddDays(-1));
            var endTime = SystemTime.FromDateTime(DateTime.Now.AddYears(validityYears));
            CertExtensions extensions = BuildExtensions(allocations);

            IntPtr context = CertCreateSelfSignCertificate(
                provider,
                ref subjectBlob,
                0,
                ref keyProvInfo,
                IntPtr.Zero,
                ref startTime,
                ref endTime,
                ref extensions);

            if (context == IntPtr.Zero)
                throw new Win32Exception(Marshal.GetLastWin32Error());

            try
            {
                return new X509Certificate2(context);
            }
            finally
            {
                CertFreeCertificateContext(context);
            }
        }
        finally
        {
            foreach (IntPtr allocation in allocations)
                Marshal.FreeHGlobal(allocation);
        }
    }

    private static CertExtensions BuildExtensions(List<IntPtr> allocations)
    {
        X509Extension[] extensions =
        [
            new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, critical: false),
            new X509EnhancedKeyUsageExtension(new OidCollection { new(CodeSigningUsageOid) }, critical: false),
        ];

        int size = Marshal.SizeOf<CertExtension>();
        IntPtr array = Marshal.AllocHGlobal(size * extensions.Length);
        allocations.Add(array);

        for (int index = 0; index < extensions.Length; index++)
        {
            byte[] value = extensions[index].RawData;
            IntPtr valuePointer = Marshal.AllocHGlobal(value.Length);
            Marshal.Copy(value, 0, valuePointer, value.Length);
            allocations.Add(valuePointer);

            Oid? oid = extensions[index].Oid;
            IntPtr oidPointer = Marshal.StringToHGlobalAnsi(oid?.Value ?? string.Empty);
            allocations.Add(oidPointer);

            var extension = new CertExtension
            {
                ObjId = oidPointer,
                Critical = 0,
                Value = new CryptoApiBlob { cbData = value.Length, pbData = valuePointer },
            };
            Marshal.StructureToPtr(extension, array + (index * size), fDeleteOld: false);
        }

        return new CertExtensions { Count = extensions.Length, Extensions = array };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CryptoApiBlob
    {
        public int cbData;
        public IntPtr pbData;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CryptKeyProvInfo
    {
        [MarshalAs(UnmanagedType.LPWStr)] public string ContainerName;
        [MarshalAs(UnmanagedType.LPWStr)] public string ProviderName;
        public uint ProviderType;
        public uint Flags;
        public uint ParameterCount;
        public IntPtr Parameters;
        public uint KeySpec;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemTime
    {
        public ushort Year;
        public ushort Month;
        public ushort DayOfWeek;
        public ushort Day;
        public ushort Hour;
        public ushort Minute;
        public ushort Second;
        public ushort Milliseconds;

        public static SystemTime FromDateTime(DateTime value) => new()
        {
            Year = (ushort)value.Year,
            Month = (ushort)value.Month,
            Day = (ushort)value.Day,
            Hour = (ushort)value.Hour,
            Minute = (ushort)value.Minute,
            Second = (ushort)value.Second,
            Milliseconds = (ushort)value.Millisecond,
        };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CertExtension
    {
        public IntPtr ObjId;
        public int Critical;
        public CryptoApiBlob Value;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CertExtensions
    {
        public int Count;
        public IntPtr Extensions;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CryptAcquireContextW(
        out IntPtr provider,
        string containerName,
        string providerName,
        uint providerType,
        uint flags);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool CryptGenKey(IntPtr provider, uint algorithm, uint flags, out IntPtr key);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

    [DllImport("advapi32.dll")]
    private static extern bool CryptDestroyKey(IntPtr key);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

    [DllImport("advapi32.dll")]
    private static extern bool CryptReleaseContext(IntPtr provider, uint flags);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

    [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CertCreateSelfSignCertificate(
        IntPtr provider,
        ref CryptoApiBlob subject,
        uint flags,
        ref CryptKeyProvInfo keyProvInfo,
        IntPtr signatureAlgorithm,
        ref SystemTime startTime,
        ref SystemTime endTime,
        ref CertExtensions extensions);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

    [DllImport("crypt32.dll")]
    private static extern bool CertFreeCertificateContext(IntPtr context);
}
