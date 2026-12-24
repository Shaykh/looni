using Pnmt.Infrastructure.Common.Messaging;

namespace Pnmt.IntegrationTests.Messaging;

public static class CreateSampleThenFailHandler
{
    public static async Task Handle(CreateSampleThenFail command, TestDbContext db, IIntegrationEventPublisher events, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(events);

        db.Samples.Add(new Sample { Id = command.Id, Label = command.Label });
        await events.PublishAsync(new SampleCreatedV1(command.Id), ct: ct);

        // La ligne est écrite dans la transaction avant l'échec : seul un rollback peut la faire disparaître.
        await db.SaveChangesAsync(ct);
        throw new SampleFailureException();
    }
}
