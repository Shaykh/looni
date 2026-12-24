using Pnmt.Infrastructure.Common.Messaging;

namespace Pnmt.IntegrationTests.Messaging;

public static class CreateSampleHandler
{
    public static async Task Handle(CreateSample command, TestDbContext db, IIntegrationEventPublisher events, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(events);

        db.Samples.Add(new Sample { Id = command.Id, Label = command.Label });
        await events.PublishAsync(new SampleCreatedV1(command.Id), ct: ct);
    }
}
