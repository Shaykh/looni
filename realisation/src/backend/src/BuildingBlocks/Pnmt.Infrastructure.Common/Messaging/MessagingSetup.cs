using System.Reflection;
using System.Text.Json;
using JasperFx.Resources;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.ErrorHandling;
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

    public static IHostBuilder UsePnmtMessaging(this IHostBuilder host, IConfiguration configuration, params string[] activeProfiles)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(configuration);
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
        });

        return host.UseWolverine(options =>
        {
            // Les handlers sont découverts dans l'hôte, pas dans l'assembly qui porte cette configuration.
            options.ApplicationAssembly = Assembly.Load(new AssemblyName(applicationName));
            options.ServiceName = activeProfiles.Length == 0
                ? applicationName
                : $"{applicationName}:{string.Join('+', activeProfiles)}";

            options.UseSystemTextJsonForSerialization(json => json.PropertyNamingPolicy = JsonNamingPolicy.CamelCase);
            UsePostgresqlOutbox(options, connectionString);
            UseRabbitMqTopology(options, rabbit);
            UseRetryPolicy(options);
        });
    }

    private static void UsePostgresqlOutbox(WolverineOptions options, string connectionString)
    {
        options.PersistMessagesWithPostgresql(connectionString, StorageSchema);
        options.UseEntityFrameworkCoreTransactions();
        options.Policies.AutoApplyTransactions();
        options.Policies.UseDurableOutboxOnAllSendingEndpoints();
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
        transport.DeclareExchange(CommandsExchange, exchange =>
        {
            exchange.ExchangeType = ExchangeType.Direct;
            exchange.IsDurable = true;
        });

        options.PublishMessagesToRabbitMqExchange<IIntegrationEventEnvelope>(EventsExchange, envelope => envelope.EventName);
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
