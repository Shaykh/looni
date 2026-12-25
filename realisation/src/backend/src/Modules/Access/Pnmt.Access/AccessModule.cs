using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pnmt.Access.Application.Subjects;
using Pnmt.Access.Contracts;
using Pnmt.Access.Infrastructure;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.Infrastructure.Common.Security;
using StackExchange.Redis;

namespace Pnmt.Access;

public static class AccessModule
{
    public const string Name = "access";   // schéma PostgreSQL et préfixe producteur

    /// <summary>Chaîne de connexion à Valkey ; facultative : sans elle, le cache reste en mémoire.</summary>
    public const string CacheConnectionName = "Valkey";

    public static IServiceCollection AddAccessModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddModuleDbContext<AccessDbContext>(Name);
        services.TryAddSingleton(TimeProvider.System);
        AddSubjectCache(services, configuration.GetConnectionString(CacheConnectionName));

        services.AddSingleton<SubjectStore>();
        services.AddSingleton<SubjectCache>();
        services.AddSingleton<ISubjectCache>(provider => provider.GetRequiredService<SubjectCache>());
        services.AddSingleton<ISubjectResolver, SubjectResolver>();
        // Enregistrements par type : Wolverine ne résout pas de fabrique dans un handler.
        services.AddHttpContextAccessor();
        services.AddScoped<IScopeGuard, ScopeGuard>();
        services.AddSingleton<IAccessModule, AccessModuleFacade>();
        return services;
    }

    public static IEndpointRouteBuilder MapAccessEndpoints(this IEndpointRouteBuilder app)
        => app;

    private static void AddSubjectCache(IServiceCollection services, string? valkey)
    {
        if (!string.IsNullOrWhiteSpace(valkey))
        {
            services.AddStackExchangeRedisCache(options => Configure(options, valkey));
        }

        services.AddHybridCache();
    }

    // Valkey injoignable : échec rapide puis lecture en base, au lieu de requêtes mises en attente.
    private static void Configure(RedisCacheOptions options, string connectionString)
    {
        var redis = ConfigurationOptions.Parse(connectionString);
        redis.AbortOnConnectFail = false;
        redis.ConnectTimeout = 1000;
        redis.SyncTimeout = 500;
        redis.AsyncTimeout = 500;
        redis.BacklogPolicy = BacklogPolicy.FailFast;
        // Les messages d'erreur, journalisés, ne reprennent ni clé ni commande.
        redis.IncludeDetailInExceptions = false;

        options.ConfigurationOptions = redis;
        options.InstanceName = "pnmt:";
    }
}
