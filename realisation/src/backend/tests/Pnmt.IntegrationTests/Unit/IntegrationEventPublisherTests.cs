using System.Reflection;
using System.Text.Json;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel.Messaging;
using Shouldly;
using Wolverine;

namespace Pnmt.IntegrationTests.Unit;

/// <summary>Tests sans broker : le bus Wolverine est remplacé par un proxy qui retient les messages publiés.</summary>
public sealed class IntegrationEventPublisherTests
{
    private static readonly JsonSerializerOptions CamelCase = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    [Fact]
    public async Task Envelope_is_serialized_in_camel_case_without_empty_optional_fields()
    {
        var envelope = await PublishAsync(new ValidEvent(7));

        var json = JsonSerializer.SerializeToElement(envelope, envelope.GetType(), CamelCase);

        json.EnumerateObject().Select(property => property.Name).ShouldBe(
            [
                "eventId", "eventType", "eventName", "eventVersion", "topic", "producer", "occurredAt",
                "correlationId", "dataClassification", "payload",
            ],
            ignoreOrder: true);
        json.GetProperty("eventId").GetGuid().Version.ShouldBe(7);
        json.GetProperty("eventVersion").GetInt32().ShouldBe(12);
        json.GetProperty("dataClassification").GetString().ShouldBe("internal");
        json.GetProperty("payload").GetProperty("number").GetInt32().ShouldBe(7);
    }

    [Fact]
    public Task Name_without_version_suffix_is_refused() => ShouldRefuseAsync(new NoSuffixEvent(), "does not end with '.vN'");

    [Fact]
    public Task Name_with_a_non_numeric_version_is_refused() => ShouldRefuseAsync(new BadVersionEvent(), "does not end with '.vN'");

    [Fact]
    public Task Type_without_attribute_is_refused() => ShouldRefuseAsync(new UnmarkedEvent(), "is not marked with [IntegrationEvent]");

    [Fact]
    public async Task Envelope_actor_is_the_internal_user_identifier()
    {
        var actor = Guid.CreateVersion7();

        var envelope = await PublishAsync(new ValidEvent(1), actor);

        ((IntegrationEventEnvelope<ValidEvent>)envelope).ActorUserId.ShouldBe(actor);
    }

    private static async Task ShouldRefuseAsync<T>(T payload, string reason)
        where T : notnull
    {
        var exception = await Should.ThrowAsync<InvalidOperationException>(() => PublishAsync(payload));

        exception.Message.ShouldContain(reason);
    }

    private static async Task<object> PublishAsync<T>(T payload, Guid? actor = null)
        where T : notnull
    {
        var bus = DispatchProxy.Create<IMessageBus, RecordingBus>();
        var publisher = new WolverineIntegrationEventPublisher(
            bus, new AnonymousUser { UserId = actor }, TimeProvider.System);

        await publisher.PublishAsync(payload, ct: TestContext.Current.CancellationToken);

        return ((RecordingBus)(object)bus).Messages.ShouldHaveSingleItem();
    }

    [IntegrationEvent("test.valid.v12", DataClassification.Internal)]
    private sealed record ValidEvent(int Number);

    [IntegrationEvent("test.no-suffix", DataClassification.Internal)]
    private sealed record NoSuffixEvent;

    [IntegrationEvent("test.bad-version.vx", DataClassification.Internal)]
    private sealed record BadVersionEvent;

    private sealed record UnmarkedEvent;

    private sealed class AnonymousUser : ICurrentUser
    {
        public bool IsAuthenticated => false;

        public string? Subject => null;

        public string? Email => null;

        public IReadOnlyCollection<string> Roles => [];

        public bool HasMfa => false;

        public Guid? UserId { get; init; }

        public IReadOnlyCollection<string> UsableRoles => [];

        public IReadOnlyCollection<SubjectAffiliation> Affiliations => [];
    }

    // Ni scellée ni privée : DispatchProxy en dérive (CA1852).
    public class RecordingBus : DispatchProxy
    {
        public IList<object> Messages { get; } = [];

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (!string.Equals(targetMethod?.Name, nameof(IMessageBus.PublishAsync), StringComparison.Ordinal))
            {
                throw new NotSupportedException(targetMethod?.Name);
            }

            Messages.Add(args![0]!);
            return default(ValueTask);
        }
    }
}
