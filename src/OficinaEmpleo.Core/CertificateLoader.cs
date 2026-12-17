using System.Security.Cryptography.X509Certificates;

namespace OficinaEmpleo.Core;

public static class CertificateLoader
{
    public static X509Certificate2 LoadFromPfx(string path, string? password)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("La ruta del certificado está vacía.", nameof(path));
        if (!File.Exists(path))
            throw new FileNotFoundException($"No se encontró el certificado: {path}", path);

        return new X509Certificate2(path, password,
            X509KeyStorageFlags.Exportable | X509KeyStorageFlags.EphemeralKeySet);
    }

    public static X509Certificate2? TryLoadFromPfx(string? path, string? password, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(path)) return null;
        try
        {
            return LoadFromPfx(path, password);
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }
    }

    /// <summary>
    /// Carga un certificado desde el almacén del sistema por huella (thumbprint).
    /// Útil en Windows para DNIe/Camerfirma/FNMT instalados en el almacén.
    /// </summary>
    public static X509Certificate2? LoadFromStoreByThumbprint(string thumbprint, StoreLocation location = StoreLocation.CurrentUser)
    {
        var normalized = new string(thumbprint.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        using var store = new X509Store(StoreName.My, location);
        store.Open(OpenFlags.ReadOnly);
        var matches = store.Certificates.Find(X509FindType.FindByThumbprint, normalized, validOnly: false);
        return matches.Count > 0 ? matches[0] : null;
    }

    /// <summary>
    /// Lista certificados disponibles en el almacén personal con clave privada.
    /// </summary>
    public static IReadOnlyList<CertificateInfo> ListPersonalCertificates(StoreLocation location = StoreLocation.CurrentUser)
    {
        using var store = new X509Store(StoreName.My, location);
        store.Open(OpenFlags.ReadOnly);
        return store.Certificates
            .Cast<X509Certificate2>()
            .Where(c => c.HasPrivateKey)
            .Select(c => new CertificateInfo(
                c.Subject,
                c.Issuer,
                c.Thumbprint,
                c.NotBefore,
                c.NotAfter,
                c.HasPrivateKey))
            .ToList();
    }

    public static string Describe(X509Certificate2 cert)
        => $"{cert.Subject} | Emisor: {cert.Issuer} | Válido: {cert.NotBefore:yyyy-MM-dd}..{cert.NotAfter:yyyy-MM-dd} | Huella: {cert.Thumbprint}";
}

public sealed record CertificateInfo(
    string Subject,
    string Issuer,
    string Thumbprint,
    DateTime NotBefore,
    DateTime NotAfter,
    bool HasPrivateKey);
