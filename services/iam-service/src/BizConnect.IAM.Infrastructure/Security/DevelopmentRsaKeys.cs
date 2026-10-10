using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using Microsoft.Extensions.Hosting;

namespace BizConnect.IAM.Infrastructure.Security;

/// <summary>Local developer bootstrap only. Explicitly provisioned keys always take precedence.</summary>
public static class DevelopmentRsaKeys
{
    public static JwtOptions Resolve(JwtOptions options, IHostEnvironment environment)
    {
        if (!environment.IsDevelopment() || !string.IsNullOrWhiteSpace(options.PrivateKeyPath)
            || !string.IsNullOrWhiteSpace(options.PublicKeyPath)) return options;

        try
        {
            var root = string.IsNullOrWhiteSpace(options.DevelopmentKeyDirectory)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "BizConnect", "IAM", "DevelopmentKeys")
                : options.DevelopmentKeyDirectory;
            if (!Path.IsPathFullyQualified(root)) throw new InvalidOperationException();
            Directory.CreateDirectory(root);
            if (OperatingSystem.IsWindows())
            {
                using var identity = WindowsIdentity.GetCurrent();
                var security = new DirectorySecurity();
                security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
                security.AddAccessRule(new FileSystemAccessRule(identity.User!, FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None,
                    AccessControlType.Allow));
                new DirectoryInfo(root).SetAccessControl(security);
            }
            else File.SetUnixFileMode(root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

            // Serialize first-run creation across simultaneous local service processes.
            using var lease = AcquireLock(Path.Combine(root, ".key-generation.lock"));
            var privatePath = Path.Combine(root, "jwt-private.pem");
            var publicPath = Path.Combine(root, "jwt-public.pem");
            if (!File.Exists(privatePath))
            {
                // Never rotate a lost private key silently when an existing public key remains.
                if (File.Exists(publicPath)) throw new InvalidOperationException();
                using var rsa = RSA.Create(2048);
                WriteAtomic(privatePath, rsa.ExportPkcs8PrivateKeyPem());
            }
            if (!File.Exists(publicPath))
            {
                using var rsa = RSA.Create();
                rsa.ImportFromPem(File.ReadAllText(privatePath));
                // Recover an interrupted first startup by deriving only the public half.
                WriteAtomic(publicPath, rsa.ExportSubjectPublicKeyInfoPem());
            }
            options.PrivateKeyPath = privatePath;
            options.PublicKeyPath = publicPath;
            return options;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or CryptographicException
            or ArgumentException or InvalidOperationException or System.Security.SecurityException)
        {
            throw new InvalidOperationException("Development IAM RSA keys could not be loaded or created. Check the local key directory permissions.");
        }
    }

    private static FileStream AcquireLock(string path)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (true)
        {
            try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) when (DateTime.UtcNow < deadline) { Thread.Sleep(50); }
        }
    }

    private static void WriteAtomic(string path, string pem)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var creation = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
            if (!OperatingSystem.IsWindows()) creation.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (var stream = new FileStream(temporary, creation))
            using (var writer = new StreamWriter(stream)) writer.Write(pem);
            File.Move(temporary, path, overwrite: false);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
