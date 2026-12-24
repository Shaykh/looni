using System.Globalization;
using Shouldly;

namespace Pnmt.IntegrationTests.Messaging;

[Trait("Category", "Integration")]
public sealed class EnvelopeTests(MessagingHostFixture messaging) : IClassFixture<MessagingHostFixture>
{
    [Fact]
    public async Task Published_message_carries_the_catalogue_envelope()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var queue = await messaging.SubscribeAsync(ct);
        var id = Guid.CreateVersion7();

        await messaging.InvokeAsync(new CreateSample(id, "envelope"), ct);

        var message = await queue.ReceiveAsync(TimeSpan.FromSeconds(30), ct);
        message.ShouldNotBeNull();
        var envelope = message.Value;
        envelope.GetProperty("eventId").GetGuid().Version.ShouldBe(7);
        envelope.GetProperty("eventType").GetString().ShouldBe("event");
        envelope.GetProperty("eventName").GetString().ShouldBe("test.sample-created.v1");
        envelope.GetProperty("eventVersion").GetInt32().ShouldBe(1);
        envelope.GetProperty("topic").GetString().ShouldBe("pnmt.events");
        envelope.GetProperty("producer").GetString().ShouldStartWith("integrationtests@");
        DateTimeOffset.Parse(envelope.GetProperty("occurredAt").GetString()!, CultureInfo.InvariantCulture)
            .Offset.ShouldBe(TimeSpan.Zero);
        envelope.GetProperty("correlationId").GetString().ShouldNotBeNullOrEmpty();
        envelope.GetProperty("dataClassification").GetString().ShouldBe("internal");
        envelope.GetProperty("payload").GetProperty("id").GetGuid().ShouldBe(id);

        // Champs optionnels absents (traitement système, sans cause ni unité).
        envelope.TryGetProperty("causationId", out _).ShouldBeFalse();
        envelope.TryGetProperty("actorUserId", out _).ShouldBeFalse();
        envelope.TryGetProperty("scopeUnitId", out _).ShouldBeFalse();
    }
}
