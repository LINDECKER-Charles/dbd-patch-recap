using System.Security.Cryptography;
using System.Text;

namespace DbdPatchRecap.Domain.Text;

public static class ContentHash
{
    /// <summary>SHA-256 du texte encodé en UTF-8, en hexadécimal minuscule (64 caractères).</summary>
    public static string Sha256Hex(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
    }
}
