using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.SharedKernel;

namespace Pnmt.IntegrationTests.Platform;

public static class RecordEntryHandler
{
    public static async Task<Result> Handle(
        RecordEntry command, LedgerDbContext db, IIntegrationEventPublisher events, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(events);

        db.Entries.Add(new LedgerEntry { Id = command.Id, Code = command.Code, OwnerLabel = command.OwnerLabel });
        await events.PublishAsync(new EntryRecordedV1(command.Id), ct: ct);
        return Result.Success();
    }
}
