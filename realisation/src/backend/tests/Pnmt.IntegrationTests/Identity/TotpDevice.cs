using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Pnmt.IntegrationTests.Identity;

/// <summary>Application d'authentification (RFC 6238, HMAC-SHA1, 6 chiffres, 30 s).</summary>
internal sealed class TotpDevice(string secret)
{
    private const int PeriodSeconds = 30;

    private long _lastStep;

    /// <summary>
    /// Keycloak refuse un code déjà utilisé : on prend le pas suivant, accepté dans la fenêtre de tolérance,
    /// et l'on n'attend que s'il faut aller au-delà.
    /// </summary>
    public async Task<string> NextCodeAsync()
    {
        var step = Math.Max(CurrentStep(), _lastStep + 1);
        while (step > CurrentStep() + 1)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(200));
        }

        _lastStep = step;

        var counter = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
#pragma warning disable CA5350 // HMAC-SHA1 : algorithme OTP du realm (otpPolicyAlgorithm).
        var hash = HMACSHA1.HashData(Encoding.UTF8.GetBytes(secret), counter);
#pragma warning restore CA5350
        var offset = hash[^1] & 0x0F;
        var value = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(offset, 4)) & 0x7FFFFFFF;

        return (value % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static long CurrentStep() => DateTimeOffset.UtcNow.ToUnixTimeSeconds() / PeriodSeconds;
}
