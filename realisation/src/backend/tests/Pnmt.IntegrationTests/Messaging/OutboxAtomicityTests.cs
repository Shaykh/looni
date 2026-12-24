using Shouldly;

namespace Pnmt.IntegrationTests.Messaging;

[Trait("Category", "Integration")]
public sealed class OutboxAtomicityTests(MessagingHostFixture messaging) : IClassFixture<MessagingHostFixture>
{
    [Fact]
    public async Task Committed_command_writes_the_row_and_delivers_the_message()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var queue = await messaging.SubscribeAsync(ct);
        var id = Guid.CreateVersion7();

        await messaging.InvokeAsync(new CreateSample(id, "committed"), ct);

        var message = await queue.ReceiveAsync(TimeSpan.FromSeconds(30), ct);
        message.ShouldNotBeNull();
        message.Value.GetProperty("payload").GetProperty("id").GetGuid().ShouldBe(id);
        (await messaging.SampleExistsAsync(id, ct)).ShouldBeTrue();
    }

    [Fact]
    public async Task Failed_command_writes_no_row_and_sends_no_message()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var queue = await messaging.SubscribeAsync(ct);
        var id = Guid.CreateVersion7();

        await Should.ThrowAsync<SampleFailureException>(() => messaging.InvokeAsync(new CreateSampleThenFail(id, "rolled back"), ct));

        (await queue.ReceiveAsync(TimeSpan.FromSeconds(5), ct)).ShouldBeNull();
        (await messaging.SampleExistsAsync(id, ct)).ShouldBeFalse();
    }
}
