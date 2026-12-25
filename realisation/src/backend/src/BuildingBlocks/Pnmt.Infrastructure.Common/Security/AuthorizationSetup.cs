using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pnmt.Infrastructure.Common.Http;

namespace Pnmt.Infrastructure.Common.Security;

public static class AuthorizationSetup
{
    private const string ApiClientId = "pnmt-api";

    public static IServiceCollection AddPnmtCurrentUser(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.TryAddScoped<ICurrentUser, ClaimsCurrentUser>();
        services.TryAddScoped<IScopeFilter, ScopeFilter>();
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
                options.AddPolicy(policy, builder => Define(builder, policy));
            }
        });
        services.AddScoped<IAuthorizationHandler, RolePolicyHandler>();

        // Corps problem+json des 401 et 403 ; l'hôte enregistre AddProblemDetails().
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, ProblemAuthorizationResultHandler>();

        return services.AddPnmtCurrentUser();
    }

    /// <summary>
    /// Résout l'utilisateur en base entre l'authentification et l'autorisation (DAT §12). À placer après
    /// <c>UseAuthentication</c> ; demande un <see cref="ISubjectResolver"/> (module Access).
    /// </summary>
    public static IApplicationBuilder UsePnmtSubject(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        return app.Use(async (context, next) =>
        {
            if (context.User.Identity?.IsAuthenticated == true)
            {
                var resolver = context.RequestServices.GetRequiredService<ISubjectResolver>();
                if (await resolver.ResolveAsync(context.User, context.RequestAborted).ConfigureAwait(false) is { } subject)
                {
                    context.Features.Set(subject);
                }
            }

            await next(context).ConfigureAwait(false);
        });
    }

    // Toute politique exige un utilisateur authentifié ; les surfaces publiques sont anonymes par endpoint.
    private static void Define(AuthorizationPolicyBuilder builder, string policy)
    {
        builder.RequireAuthenticatedUser();

        // POL-003 (référentiel) : tout utilisateur authentifié sur le back-office, sans exigence de rôle.
        if (string.Equals(policy, Policies.Pol003, StringComparison.Ordinal))
        {
            return;
        }

        var roles = RolePolicies.For(policy);
        builder.AddRequirements(
            roles.Count > 0 ? new RolePolicyRequirement(roles) : new NotImplementedPolicyRequirement());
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
