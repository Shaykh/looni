using System.Globalization;
using System.Reflection;
using System.Text.Json;
using FluentValidation;
using FluentValidation.Resources;
using JasperFx.Resources;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.ErrorHandling;
using Wolverine.FluentValidation;
using Wolverine.Postgresql;
using Wolverine.RabbitMQ;

namespace Pnmt.Infrastructure.Common.Messaging;

public static class MessagingSetup
{
    public const string EventsExchange = "pnmt.events";
    public const string CommandsExchange = "pnmt.commands";
    public const string DatabaseConnectionName = "Pnmt";

    /// <summary>Schéma commun des tables Outbox/Inbox (décision D1 de l'itération 00).</summary>
    public const string StorageSchema = "wolverine";

    /// <summary>Seul profil de worker qui écoute des files RabbitMQ.</summary>
    public const string ConsumerProfile = "background";

    /// <summary>Bus commun aux deux hôtes (DAT §6).</summary>
    /// <param name="moduleAssemblies">Assemblies des modules, où sont découverts handlers et validateurs.</param>
    /// <param name="activeProfiles">Profils du worker ; aucun pour l'API. Seul <see cref="ConsumerProfile"/> consomme.</param>
    public static IHostBuilder UsePnmtMessaging(
        this IHostBuilder host,
        IConfiguration configuration,
        IReadOnlyCollection<Assembly> moduleAssemblies,
        params string[] activeProfiles)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(moduleAssemblies);
        ArgumentNullException.ThrowIfNull(activeProfiles);

        var connectionString = configuration.GetConnectionString(DatabaseConnectionName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException($"ConnectionStrings:{DatabaseConnectionName} is required.");
        }

        var rabbit = configuration.GetSection(MessagingOptions.SectionName).Get<MessagingOptions>() ?? new MessagingOptions();
        if (string.IsNullOrWhiteSpace(rabbit.Host) || string.IsNullOrWhiteSpace(rabbit.UserName) || string.IsNullOrWhiteSpace(rabbit.Password))
        {
            throw new InvalidOperationException(
                "Pnmt:Messaging:Host, UserName and Password are required (password from environment variables or user-secrets).");
        }

        var applicationName = string.Empty;
        host.ConfigureServices((context, services) =>
        {
            applicationName = context.HostingEnvironment.ApplicationName;
            services.TryAddSingleton(TimeProvider.System);
            services.TryAddScoped<IIntegrationEventPublisher, WolverineIntegrationEventPublisher>();
            services.TryAddScoped<IIntegrationCommandPublisher, WolverineIntegrationCommandPublisher>();
        });

        return host.UseWolverine(options =>
        {
            // Les handlers sont découverts dans l'hôte, pas dans l'assembly qui porte cette configuration.
            options.ApplicationAssembly = Assembly.Load(new AssemblyName(applicationName));
            // Wolverine en fait une URI (wolverine://<nom>) : ni ":" ni "+", sous peine d'échec au démarrage.
            options.ServiceName = string.Join('-', [applicationName, .. activeProfiles]);

            foreach (var assembly in moduleAssemblies)
            {
                options.Discovery.IncludeAssembly(assembly);
            }

            // Les files restent déclarées par tous les hôtes (un événement publié n'est jamais perdu faute de file),
            // mais seul le profil background les écoute. Les files locales ne sont pas concernées.
            options.DisableAllExternalListeners = !activeProfiles.Contains(ConsumerProfile, StringComparer.Ordinal);

            options.UseSystemTextJsonForSerialization(json => json.PropertyNamingPolicy = JsonNamingPolicy.CamelCase);
            UsePostgresqlOutbox(options, connectionString);
            UseRabbitMqTopology(options, rabbit);
            UseRetryPolicy(options);
            options.Policies.Add(new ResultRollbackPolicy());

            // Après l'ajout des assemblies : les validateurs sont enregistrés par balayage de celles-ci.
            options.Services.AddSingleton(typeof(IFailureAction<>), typeof(RedactedFailureAction<>));
            options.UseFluentValidation();
            UseFrenchValidationMessages();
        });
    }

    /// <summary>
    /// Les interfaces affichent ces messages sous le champ : en français quelle que soit la culture de l'hôte, et sans
    /// nom de propriété (les messages par défaut de la bibliothèque le citent, en anglais). Un validateur par défaut
    /// nouvellement utilisé demande sa traduction ici (ValidationLanguageTests).
    /// </summary>
    private static void UseFrenchValidationMessages()
    {
        const string culture = "fr";
        var messages = (LanguageManager)ValidatorOptions.Global.LanguageManager;
        messages.Culture = CultureInfo.GetCultureInfo(culture);
        messages.AddTranslation(culture, "NotEmptyValidator", "Valeur obligatoire.");
        messages.AddTranslation(culture, "NotNullValidator", "Valeur obligatoire.");
        messages.AddTranslation(culture, "MaximumLengthValidator", "{MaxLength} caractères au plus.");
        messages.AddTranslation(culture, "EmailValidator", "Adresse de courriel invalide.");
    }

    private static void UsePostgresqlOutbox(WolverineOptions options, string connectionString)
    {
        options.PersistMessagesWithPostgresql(connectionString, StorageSchema);
        options.UseEntityFrameworkCoreTransactions();
        options.Policies.AutoApplyTransactions();
        options.Policies.UseDurableOutboxOnAllSendingEndpoints();
        // Inbox : un message reçu en double n'est traité qu'une fois ; un message local survit à un arrêt.
        options.Policies.UseDurableInboxOnAllListeners();
        options.Policies.UseDurableLocalQueues();
        options.Services.AddResourceSetupOnStartup();
    }

    private static void UseRabbitMqTopology(WolverineOptions options, MessagingOptions rabbit)
    {
        var transport = options.UseRabbitMq(factory =>
        {
            factory.HostName = rabbit.Host;
            factory.Port = rabbit.Port;
            factory.VirtualHost = rabbit.VirtualHost;
            factory.UserName = rabbit.UserName;
            factory.Password = rabbit.Password;
        });
        transport.AutoProvision();
        transport.DeclareExchange(EventsExchange, exchange =>
        {
            exchange.ExchangeType = ExchangeType.Topic;
            exchange.IsDurable = true;
        });

        options.PublishMessagesToRabbitMqExchange<IIntegrationEventEnvelope>(EventsExchange, envelope => envelope.EventName);
        options.PublishMessagesToRabbitMqExchange<IIntegrationCommandEnvelope>(CommandsExchange, envelope => envelope.Queue);

        // Après la publication ci-dessus, qui impose le type topic à l'exchange.
        transport.DeclareExchange(CommandsExchange, exchange =>
        {
            exchange.ExchangeType = ExchangeType.Direct;
            exchange.IsDurable = true;
        });
    }

    // 5 reprises (DAT §6) puis file de rejet.
    private static void UseRetryPolicy(WolverineOptions options) =>
        options.OnAnyException()
            .ScheduleRetry(
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(10),
                TimeSpan.FromMinutes(1),
                TimeSpan.FromMinutes(5),
                TimeSpan.FromMinutes(5))
            .Then.MoveToErrorQueue();
}
