using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MimeKit;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.IntegrationTests.Access;
using Pnmt.IntegrationTests.Fixtures;
using Pnmt.Notification.Application;
using Pnmt.Notification.Contracts.Commands;
using Pnmt.Notification.Infrastructure;
using Pnmt.SharedKernel.Messaging;
using Shouldly;
using Wolverine;

namespace Pnmt.IntegrationTests.Notification;

/// <summary>API et Mailpit ; un par classe de test.</summary>
public class NotificationApiFixture(PlatformContainersFixture containers) : AccessApiFixture(containers)
{
    public const string Portal = "http://portail.test.invalid";
    public const string Backoffice = "http://backoffice.test.invalid";
    public const string Sender = "plateforme@pnmt.test.invalid";

    private const int SmtpPort = 1025;
    private const int HttpPort = 8025;
    private const int PageSize = 1000;

    private readonly HttpClient _http = new();
    private IContainer? _mailpit;
    private bool _workerStarted;

    public CapturedLogs Logs { get; } = new();

    public SendFailures Failures { get; } = new();

    public static string[] Queues { get; } =
    [
        NotificationTopology.RoleQueue,
        NotificationTopology.AffiliationRequestedQueue,
        NotificationTopology.AffiliationDecidedQueue,
        NotificationTopology.AffiliationExpiringQueue,
        NotificationTopology.ProviderExpiringQueue,
        SendNotificationV1.QueueName,
    ];

    private IContainer Mailpit => _mailpit ?? throw new InvalidOperationException("Mailpit is not started.");

    /// <summary>Un seul worker <c>background</c> par classe.</summary>
    public void EnsureWorker()
    {
        if (!_workerStarted)
        {
            _workerStarted = true;
            StartWorker("background");
        }
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        _http.Dispose();
        if (_mailpit is not null)
        {
            await _mailpit.DisposeAsync();
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>Adresse d'un compte créé par <see cref="AccessSeed"/>.</summary>
    public static string AddressOf(Actor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return $"{actor.Subject}@seed.test.invalid";
    }

    public async Task<IReadOnlyList<SentMail>> MailsToAsync(string address)
    {
        var server = new Uri($"http://{Mailpit.Hostname}:{Mailpit.GetMappedPublicPort(HttpPort)}");
        var found = await _http.GetFromJsonAsync<JsonElement>(
            new Uri(server, $"/api/v1/search?limit={PageSize}&query=" + Uri.EscapeDataString($"to:\"{address}\"")),
            TestContext.Current.CancellationToken);
        var messages = found.GetProperty("messages").EnumerateArray().ToArray();
        // Une page tronquée fausserait les comptes exacts.
        messages.Length.ShouldBe(found.GetProperty("messages_count").GetInt32());

        var mails = new List<SentMail>();
        foreach (var item in messages)
        {
            using var stream = new MemoryStream(await _http.GetByteArrayAsync(
                new Uri(server, $"/api/v1/message/{item.GetProperty("ID").GetString()}/raw"),
                TestContext.Current.CancellationToken));
            using var message = await MimeMessage.LoadAsync(stream, TestContext.Current.CancellationToken);
            mails.Add(new SentMail(
                message.From.Mailboxes.Single().Address,
                message.Subject!,
                message.TextBody!.ReplaceLineEndings("\n")));
        }

        return mails;
    }

    /// <summary>Attend au moins un courriel, puis que tout soit traité : la liste rendue est définitive.</summary>
    public async Task<IReadOnlyList<SentMail>> SettledMailsToAsync(string address)
    {
        await Poll.UntilNotNullAsync(async () => (await MailsToAsync(address)).Count > 0 ? "received" : null);
        await SettleAsync();
        return await MailsToAsync(address);
    }

    /// <summary>Attend que les files soient vides.</summary>
    public async Task SettleAsync()
    {
        await Poll.UntilNotNullAsync(async () =>
        {
            foreach (var queue in Queues)
            {
                if (await QueueDepthAsync(queue) != 0)
                {
                    return null;
                }
            }

            return "empty";
        });
        await Task.Delay(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
    }

    public Task<long> CountAsync(Guid recipient, string status) => ScalarAsync(
        "SELECT count(*) FROM notification.notification WHERE recipient_user_id = @user AND status = @status",
        ("user", recipient),
        ("status", status));

    /// <summary>Publie une enveloppe telle quelle : deux fois la même, c'est un événement rejoué.</summary>
    public async Task PublishRawAsync<T>(T envelope)
        where T : notnull
    {
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().PublishAsync(envelope);
    }

    public static IntegrationEventEnvelope<T> EventEnvelope<T>(string name, T payload) => new()
    {
        EventId = Guid.CreateVersion7(),
        EventType = "event",
        EventName = name,
        EventVersion = 1,
        Topic = MessagingSetup.EventsExchange,
        Producer = "access@test",
        OccurredAt = DateTimeOffset.UtcNow,
        CorrelationId = Guid.NewGuid().ToString(),
        DataClassification = DataClassification.Internal,
        Payload = payload,
    };

    protected override async Task<IReadOnlyDictionary<string, string?>> CreateSettingsAsync()
    {
        _mailpit = new ContainerBuilder("axllent/mailpit:v1.35.1")
            .WithPortBinding(SmtpPort, assignRandomHostPort: true)
            .WithPortBinding(HttpPort, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(
                request => request.ForPort(HttpPort).ForPath("/readyz")))
            .Build();
        await _mailpit.StartAsync();

        return new Dictionary<string, string?>(await base.CreateSettingsAsync(), StringComparer.Ordinal)
        {
            ["Pnmt:Smtp:Host"] = _mailpit.Hostname,
            ["Pnmt:Smtp:Port"] = _mailpit.GetMappedPublicPort(SmtpPort).ToString(CultureInfo.InvariantCulture),
            ["Pnmt:Smtp:Security"] = "None",
            ["Pnmt:Smtp:From"] = Sender,
            ["Pnmt:Notification:PortalBaseUrl"] = Portal,
            // Barre finale volontaire : elle ne doit pas être doublée dans les liens.
            ["Pnmt:Notification:BackofficeBaseUrl"] = Backoffice + "/",
        };
    }

    protected override void ConfigureServices(IServiceCollection services, string host)
    {
        base.ConfigureServices(services, host);
        services.AddSingleton<ILoggerFactory>(_ => LoggerFactory.Create(logging => logging
            .SetMinimumLevel(LogLevel.Trace)
            .AddProvider(Logs)));
        services.AddSingleton(Failures);
        services.AddSingleton<SmtpEmailSender>();
        services.AddSingleton<IEmailSender, FailingOnceSender>();
    }
}
