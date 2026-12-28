using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Pnmt.IntegrationTests.Fixtures;

/// <summary>
/// Jetons d'accès signés par une clé générée à chaque exécution, à la forme de ceux de Keycloak (Sécurité §8).
/// L'API de test vérifie réellement signature, émetteur, audience et expiration.
/// </summary>
public sealed class TestTokenIssuer : IDisposable
{
    private const string Issuer = "https://tokens.test.invalid/realms/pnmt";
    private const string Audience = "pnmt-api";

    private readonly RSA _rsa = RSA.Create(2048);
    private readonly RsaSecurityKey _key;

    public TestTokenIssuer() => _key = new RsaSecurityKey(_rsa) { KeyId = Guid.NewGuid().ToString("N") };

    /// <summary>Remplace la lecture des métadonnées de Keycloak par la clé de test.</summary>
    public void Trust(IServiceCollection services) =>
        services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            var metadata = new OpenIdConnectConfiguration { Issuer = Issuer };
            metadata.SigningKeys.Add(_key);
            options.Configuration = metadata;
        });

    /// <param name="acr">Niveau d'authentification : <c>mfa</c> après un second facteur.</param>
    /// <param name="authenticatedAt">Claim <c>auth_time</c> ; absent : aucune nouvelle authentification à traiter.</param>
    public string Create(
        string? subject = null,
        IReadOnlyCollection<string>? roles = null,
        string acr = "pwd",
        string? email = null,
        bool emailVerified = true,
        DateTimeOffset? authenticatedAt = null)
    {
        var claims = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["acr"] = acr,
            ["resource_access"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                [Audience] = new Dictionary<string, object>(StringComparer.Ordinal) { ["roles"] = roles?.ToArray() ?? [] },
            },
        };
        if (email is not null)
        {
            claims["email"] = email;
            claims["email_verified"] = emailVerified;
        }

        if (authenticatedAt is { } at)
        {
            claims["auth_time"] = at.ToUnixTimeSeconds();
        }

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            Subject = new ClaimsIdentity([new Claim("sub", subject ?? Guid.NewGuid().ToString())]),
            Claims = claims,
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.RsaSha256),
        });
    }

    public void Dispose() => _rsa.Dispose();
}
