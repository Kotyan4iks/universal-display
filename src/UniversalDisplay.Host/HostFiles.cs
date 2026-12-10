using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using UniversalDisplay.Core;

namespace UniversalDisplay.Host;

internal sealed record HostPreferences(string Language = "ru", string Theme = "dark", string? AdbPath = null);

internal sealed class HostFiles : IDisposable
{
    private readonly string directory;
    private readonly string preferencesPath;
    private readonly FileStream lease;
    internal string RegistryPath => Path.Combine(directory, "devices.json");
    internal HostPreferences Preferences { get; set; }

    public HostFiles(string directory)
    {
        this.directory = Path.GetFullPath(directory);
        Directory.CreateDirectory(this.directory);
        preferencesPath = Path.Combine(this.directory, "preferences.json");
        try
        {
            lease = new FileStream(Path.Combine(this.directory, "host.lock"), FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException exception) when ((exception.HResult & 0xffff) is 32 or 33)
        {
            throw new IOException("Universal Display is already using this profile folder.", exception);
        }
        try
        {
            Preferences = File.Exists(preferencesPath)
                ? JsonSerializer.Deserialize<HostPreferences>(File.ReadAllBytes(preferencesPath)) ?? new()
                : new HostPreferences();
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    public void Dispose() => lease.Dispose();

    internal void SavePreferences() => Write(preferencesPath, JsonSerializer.SerializeToUtf8Bytes(Preferences));

    internal X509Certificate2 LoadIdentity()
    {
        string path = Path.Combine(directory, "host-identity.dpapi");
        if (File.Exists(path))
        {
            byte[] pkcs12 = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
            try { return HostCertificate.LoadPkcs12(pkcs12); }
            finally { CryptographicOperations.ZeroMemory(pkcs12); }
        }

        byte[] generated = HostCertificate.CreatePkcs12();
        try
        {
            Write(path, ProtectedData.Protect(generated, null, DataProtectionScope.CurrentUser));
            return HostCertificate.LoadPkcs12(generated);
        }
        finally { CryptographicOperations.ZeroMemory(generated); }
    }

    private static void Write(string path, byte[] bytes)
    {
        string pending = path + ".tmp";
        try
        {
            File.WriteAllBytes(pending, bytes);
            File.Move(pending, path, overwrite: true);
        }
        finally { File.Delete(pending); }
    }
}
