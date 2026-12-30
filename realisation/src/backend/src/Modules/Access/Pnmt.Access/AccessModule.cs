using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;
using Pnmt.Access.Application.Affiliations;
using Pnmt.Access.Application.Identity;
using Pnmt.Access.Application.Jobs;
using Pnmt.Access.Application.Profile;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Endpoints;
using Pnmt.Access.Infrastructure.Keycloak;
using Pnmt.Infrastructure.Common.Identity;
using Wolverine;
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

    /// <summary>File locale durable des recopies vers le fournisseur d'identité (D3).</summary>
    public const string IdentitySyncQueue = "identity-sync";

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
        AddAccountManagement(services, configuration);
        AddAffiliations(services, configuration);
        services.AddScoped<IExpiryStore, ExpiryStore>();
        services.AddScoped<IAccountCommandRunner, AccountCommandRunner>();
        return services;
    }

    /// <summary>Traitements d'échéance quotidiens (D10), pour le seul profil <c>background</c> des workers.</summary>
    public static IServiceCollection AddAccessDailyJobs(this IServiceCollection services)
    {
        services.AddHostedService<ExpiredAccountsJob>();
        services.AddHostedService<AffiliationDeadlinesJob>();
        services.AddHostedService<StudentNumberErasureJob>();
        return services;
    }

    /// <summary>Refuse le démarrage d'un hôte sans clé valide de chiffrement des numéros d'étudiant (D8).</summary>
    public static IServiceCollection RequireStudentNumberKey(this IServiceCollection services)
    {
        services.AddOptions<StudentNumberOptions>().ValidateOnStart();
        return services;
    }

    /// <summary>
    /// Refuse le démarrage d'un hôte sans configuration du fournisseur d'identité. Tout hôte qui partage la
    /// messagerie peut reprendre une recopie laissée par un autre : sans configuration, elle finirait en rejet.
    /// </summary>
    public static IServiceCollection RequireIdentityProvider(this IServiceCollection services)
    {
        services.AddOptions<KeycloakOptions>()
            .Validate(
                options => options.IsComplete,
                "Pnmt:Identity is incomplete: BaseUrl, Realm, AdminClientId, AdminClientSecret and ApiClientUuid are "
                + "required (secret: environment variable Pnmt__Identity__AdminClientSecret).")
            .ValidateOnStart();
        return services;
    }

    public static IEndpointRouteBuilder MapAccessEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var users = app.MapGroup(UserEndpoints.Route).WithTags("Utilisateurs");
        UserEndpoints.Map(users);
        RoleAssignmentEndpoints.Map(users, app);
        AffiliationEndpoints.Map(users, app);
        MyProfileEndpoints.Map(app);
        return app;
    }

    private static void AddAccountManagement(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IUserAccounts, UserAccounts>();
        services.AddScoped<IUserDirectory, UserDirectory>();
        services.AddScoped<IIdentityAccountStates, IdentityAccountStates>();
        services.AddScoped<IIdentitySync, IdentitySync>();
        services.AddScoped<AccessCommandRunner>();
        services.AddSingleton<IdentitySyncMonitor>();

        services.AddOptions<KeycloakOptions>().Bind(configuration.GetSection(KeycloakOptions.SectionName));
        // Aucun journal HttpClient (adresses, en-têtes) ; seules les écritures déclarées idempotentes sont retentées.
        services.AddHttpClient(KeycloakIdentityProvider.ClientName)
            .RemoveAllLoggers()
            .AddStandardResilienceHandler(options => RetryIdempotentOnly(options.Retry));
        services.AddSingleton<IIdentityProvider, KeycloakIdentityProvider>();
        // Résolu par la seule commande --seed-demo, hors de tout handler.
        services.AddSingleton<ISeedCredentials>(
            provider => (KeycloakIdentityProvider)provider.GetRequiredService<IIdentityProvider>());

        services.ConfigureWolverine(options =>
            options.PublishMessage<SyncIdentityAccount>().ToLocalQueue(IdentitySyncQueue).UseDurableInbox());
    }

    // La suppression d'un compte, qui compense une création échouée, est rejouable ; la création ne l'est pas.
    private static void RetryIdempotentOnly(HttpRetryStrategyOptions retry)
    {
        var transient = retry.ShouldHandle;
        retry.DisableForUnsafeHttpMethods();
        var safeMethodsOnly = retry.ShouldHandle;
        retry.ShouldHandle = args =>
            args.Context.GetRequestMessage()?.Options.TryGetValue(KeycloakIdentityProvider.Idempotent, out _) == true
                ? transient(args)
                : safeMethodsOnly(args);
    }

    private static void AddAffiliations(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IAffiliationStore, AffiliationStore>();
        services.AddScoped<IAffiliationDirectory, AffiliationDirectory>();
        services.AddScoped<IMyProfileReader, MyProfileReader>();
        services.AddOptions<StudentNumberOptions>().Bind(configuration.GetSection(StudentNumberOptions.SectionName));
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<StudentNumberOptions>, StudentNumberOptionsValidator>());
        services.AddSingleton<IStudentNumberProtector, StudentNumberProtector>();
    }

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
