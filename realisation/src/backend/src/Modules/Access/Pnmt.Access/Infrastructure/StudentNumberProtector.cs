using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pnmt.Access.Application.Affiliations;

namespace Pnmt.Access.Infrastructure;

/// <summary>
/// AES-256-GCM (D8). Forme enregistrée : version du format (1 octet), numéro de clé (1), nonce aléatoire (12),
/// sceau (16), chiffré. La donnée associée lie la valeur à sa demande : recopiée ailleurs, elle est illisible.
/// </summary>
public sealed partial class StudentNumberProtector(
    IOptions<StudentNumberOptions> options, ILogger<StudentNumberProtector> logger) : IStudentNumberProtector
{
    private const byte FormatVersion = 1;
    private const int NonceLength = 12;
    private const int TagLength = 16;
    private const int HeaderLength = 2;
    private const int Overhead = HeaderLength + NonceLength + TagLength;

    public byte[] Protect(Guid requestId, string studentNumber)
    {
        ArgumentException.ThrowIfNullOrEmpty(studentNumber);

        var keyId = (byte)options.Value.ActiveKeyId;
        var plain = Encoding.UTF8.GetBytes(studentNumber);
        var result = new byte[Overhead + plain.Length];
        result[0] = FormatVersion;
        result[1] = keyId;
        var nonce = result.AsSpan(HeaderLength, NonceLength);
        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(Convert.FromBase64String(options.Value.Keys[keyId]), TagLength);
        aes.Encrypt(
            nonce,
            plain,
            result.AsSpan(Overhead),
            result.AsSpan(HeaderLength + NonceLength, TagLength),
            AssociatedData(keyId, requestId));
        return result;
    }

    public string? Unprotect(Guid requestId, byte[] protectedValue)
    {
        ArgumentNullException.ThrowIfNull(protectedValue);

        if (protectedValue.Length <= Overhead || protectedValue[0] != FormatVersion
            || !options.Value.Keys.TryGetValue(protectedValue[1], out var key))
        {
            LogUnreadable(logger, requestId);
            return null;
        }

        var plain = new byte[protectedValue.Length - Overhead];
        try
        {
            using var aes = new AesGcm(Convert.FromBase64String(key), TagLength);
            aes.Decrypt(
                protectedValue.AsSpan(HeaderLength, NonceLength),
                protectedValue.AsSpan(Overhead),
                protectedValue.AsSpan(HeaderLength + NonceLength, TagLength),
                plain,
                AssociatedData(protectedValue[1], requestId));
        }
        catch (AuthenticationTagMismatchException)
        {
            LogUnreadable(logger, requestId);
            return null;
        }

        return Encoding.UTF8.GetString(plain);
    }

    private static byte[] AssociatedData(byte keyId, Guid requestId) =>
        [FormatVersion, keyId, .. requestId.ToByteArray(bigEndian: true)];

    [LoggerMessage(Level = LogLevel.Error, Message = "Student number of affiliation request {RequestId} cannot be decrypted")]
    private static partial void LogUnreadable(ILogger logger, Guid requestId);
}
