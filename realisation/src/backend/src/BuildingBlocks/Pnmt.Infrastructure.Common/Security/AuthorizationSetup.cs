using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Pnmt.Infrastructure.Common.Security;

public static class AuthorizationSetup
{
    private const string ApiClientId = "pnmt-api";

    public static IServiceCollection AddPnmtCurrentUser(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.TryAddScoped<ICurrentUser, ClaimsCurrentUser>();
        return services;
    }

    public static IServiceCollection AddPnmtAuthorization(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var auth = configuration.GetSection("Pnmt:Auth");

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = auth["Authority"];
                options.Audience = auth["Audience"];
                options.RequireHttpsMetadata = auth.GetValue("RequireHttpsMetadata", defaultValue: true);
                options.MapInboundClaims = false;
                options.TokenValidationParameters.NameClaimType = ClaimsCurrentUser.SubjectClaim;
                options.TokenValidationParameters.RoleClaimType = ClaimsCurrentUser.RoleClaim;
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = context =>
                    {
                        MapClientRoles(context.Principal);
                        return Task.CompletedTask;
                    },
                };
            });

        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();

            foreach (var policy in Policies.All)
            {
                options.AddPolicy(policy, builder => builder
                    .RequireAuthenticatedUser()
                    .AddRequirements(new NotImplementedPolicyRequirement()));
            }
        });

        return services.AddPnmtCurrentUser();
    }

    /// <summary>Recopie <c>resource_access.pnmt-api.roles</c> en claims de rôle.</summary>
    private static void MapClientRoles(ClaimsPrincipal? principal)
    {
        if (principal?.Identity is not ClaimsIdentity identity
            || identity.FindFirst("resource_access")?.Value is not { } resourceAccess)
        {
            return;
        }

        using var document = JsonDocument.Parse(resourceAccess);
        if (document.RootElement.ValueKind == JsonValueKind.Object
            && document.RootElement.TryGetProperty(ApiClientId, out var client)
            && client.ValueKind == JsonValueKind.Object
            && client.TryGetProperty("roles", out var roles)
            && roles.ValueKind == JsonValueKind.Array)
        {
            foreach (var role in roles.EnumerateArray())
            {
                if (role.GetString() is { } name)
                {
                    identity.AddClaim(new Claim(ClaimsCurrentUser.RoleClaim, name));
                }
            }
        }
    }
}
