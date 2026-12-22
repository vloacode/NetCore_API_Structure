using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;

namespace KitApi.Extensions;

public static class DataProtectionExtensions
{
    /// <summary>
    /// Cifra las llaves de Data Protection con un certificado RSA (.pfx): una copia de la base no basta para falsificar
    /// enlaces de email. El certificado va en DataProtection:CertificatePath o, si el hosting solo da variables de entorno,
    /// en DataProtection:CertificateBase64; su clave, en DataProtection:CertificatePassword (secreto). Sin certificado no cifra
    /// (desarrollo). Para rotarlo, agregar el anterior con UnprotectKeysWithAnyCertificate.
    /// </summary>
    public static IDataProtectionBuilder ProtectKeysFromConfiguration(this IDataProtectionBuilder builder, IConfiguration configuration)
    {
        var path = configuration["DataProtection:CertificatePath"];
        var base64 = configuration["DataProtection:CertificateBase64"];
        if (string.IsNullOrWhiteSpace(path) && string.IsNullOrWhiteSpace(base64))
            return builder;

        var bytes = string.IsNullOrWhiteSpace(path) ? Convert.FromBase64String(base64!) : File.ReadAllBytes(path);
        // En memoria, sin escribir la llave privada en el disco del servidor (macOS no lo admite).
        var flags = OperatingSystem.IsMacOS() ? X509KeyStorageFlags.DefaultKeySet : X509KeyStorageFlags.EphemeralKeySet;
        return builder.ProtectKeysWithCertificate(
            X509CertificateLoader.LoadPkcs12(bytes, configuration["DataProtection:CertificatePassword"], flags));
    }
}
