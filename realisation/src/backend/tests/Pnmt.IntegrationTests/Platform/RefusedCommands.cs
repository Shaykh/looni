// Les commandes d'essai de l'annulation sur échec sont regroupées dans un seul fichier.
#pragma warning disable MA0048
using Microsoft.EntityFrameworkCore;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.SharedKernel;
using Wolverine;

namespace Pnmt.IntegrationTests.Platform;

/// <summary>
/// Commande non auditée qui fait tout ce qu'une annulation doit emporter : écriture enregistrée, SQL direct,
/// changement suivi non enregistré, événement et message local. <see cref="Refuse"/> choisit l'issue.
/// </summary>
public sealed record RecordThenRefuse(Guid Id, bool Refuse);

public static class RecordThenRefuseHandler
{
    public static async Task<Result> Handle(
        RecordThenRefuse command, LedgerDbContext db, IIntegrationEventPublisher events, IMessageBus bus, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(bus);

        var label = command.Id.ToString("N");
        db.Entries.Add(new LedgerEntry { Id = Guid.CreateVersion7(), Code = label + "-saved", OwnerLabel = label });
        await db.SaveChangesAsync(ct);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO testledger.ledger_entry (id, code, owner_label)
            VALUES (gen_random_uuid(), {label + "-sql"}, {label})
            """,
            ct);
        db.Entries.Add(new LedgerEntry { Id = Guid.CreateVersion7(), Code = label + "-tracked", OwnerLabel = label });
        await events.PublishAsync(new EntryRecordedV1(command.Id), ct: ct);
        await bus.PublishAsync(new KeepLocal(command.Id));

        return command.Refuse ? RefusedCommands.Error : Result.Success();
    }
}

/// <summary>Commande sans base de données, donc sans transaction, qui publie avant de répondre.</summary>
public sealed record PublishThenRefuse(Guid Id, bool Refuse);

public static class PublishThenRefuseHandler
{
    public static async Task<Result<Guid>> Handle(
        PublishThenRefuse command, IIntegrationEventPublisher events, IMessageBus bus, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(bus);

        await events.PublishAsync(new EntryRecordedV1(command.Id), ct: ct);
        await bus.PublishAsync(new KeepLocal(command.Id));
        return command.Refuse ? RefusedCommands.Error : command.Id;
    }
}

/// <summary>Commande consommée depuis une file RabbitMQ, toujours refusée après avoir écrit et publié.</summary>
public sealed record RefuseFromBroker(Guid Id);

public static class RefuseFromBrokerHandler
{
    public static async Task<Result> Handle(
        RefuseFromBroker command, LedgerDbContext db, IIntegrationEventPublisher events, HostProbe probe, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(probe);

        var label = command.Id.ToString("N");
        db.Entries.Add(new LedgerEntry { Id = command.Id, Code = label, OwnerLabel = label });
        await db.SaveChangesAsync(ct);
        await events.PublishAsync(new EntryRecordedV1(command.Id), ct: ct);
        probe.Record(command.Id, "attempt");
        return RefusedCommands.Error;
    }
}

public static class RefusedCommands
{
    public static readonly Error Error = new(ErrorCodes.OrganizationDuplicate, "Refusé.", ErrorCategory.Conflict);
}
